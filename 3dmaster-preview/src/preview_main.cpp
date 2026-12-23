#include <QApplication>
#include <QCommandLineParser>
#include <QDebug>
#include <QDateTime>
#include <QDir>
#include <QFile>
#include <QMutex>
#include <QMutexLocker>
#include <QSurfaceFormat>
#include <QTextStream>
#include <QTimer>
#include <QtCore/qt_windows.h>
#include <memory>

static QMutex g_qtLogMutex;

static void qtMessageHandler(QtMsgType type, const QMessageLogContext& context, const QString& msg) {
    Q_UNUSED(context);
    const char* level = "Debug";
    switch (type) {
    case QtDebugMsg:    level = "Debug"; break;
    case QtInfoMsg:     level = "Info"; break;
    case QtWarningMsg:  level = "Warning"; break;
    case QtCriticalMsg: level = "Critical"; break;
    case QtFatalMsg:    level = "Fatal"; break;
    }

    QMutexLocker locker(&g_qtLogMutex);
    QFile f(QDir::tempPath() + "/3dmaster.log");
    if (f.open(QIODevice::WriteOnly | QIODevice::Append | QIODevice::Text)) {
        QTextStream out(&f);
        out << QDateTime::currentDateTime().toString("yyyy-MM-dd hh:mm:ss.zzz")
            << " [Qt][" << level << "] " << msg << "\n";
    }
}

#include "preview_window.h"
#include "ipc_server.h"
#include "i18n.h"

int main(int argc, char* argv[]) {
    // 启用高分屏缩放自适应
    QApplication::setHighDpiScaleFactorRoundingPolicy(Qt::HighDpiScaleFactorRoundingPolicy::PassThrough);

    QSurfaceFormat fmt;
    fmt.setSamples(4);
    // 必须显式请求 3.3 + CompatibilityProfile + DeprecatedFunctions：
    // 1) Qt WGL 后端在请求版本 < 3.2 时会忽略 setProfile（默认 2.0 请求可能被驱动升为 Core Profile）；
    // 2) 版本 >= 3.0 若未设 DeprecatedFunctions，Qt 会附加 forward-compatible 标记，导致老式 GLSL 依然失败
    fmt.setVersion(3, 3);
    fmt.setProfile(QSurfaceFormat::CompatibilityProfile);
    fmt.setOption(QSurfaceFormat::DeprecatedFunctions);
    QSurfaceFormat::setDefaultFormat(fmt);

    QApplication app(argc, argv);
    app.setApplicationName("3dmaster-preview");
    app.setOrganizationName("3dmaster");
    qInstallMessageHandler(qtMessageHandler);

    QCommandLineParser parser;
    parser.setApplicationDescription("3dmaster QuickLook Standalone Preview Daemon");
    parser.addHelpOption();

    QCommandLineOption pipeOption(QStringList() << "p" << "pipe",
        "Named pipe name for IPC communication.", "pipeName", "3dmaster_quicklook");
    parser.addOption(pipeOption);

    QCommandLineOption parentHwndOption(QStringList() << "parent",
        "Initial parent HWND to embed into.", "parentHwnd");
    parser.addOption(parentHwndOption);

    QCommandLineOption idleTimeoutOption(QStringList() << "idle-timeout",
        "Idle timeout in seconds before auto-quitting (0 to disable, default: 600s / 10min).", "seconds", "600");
    parser.addOption(idleTimeoutOption);

    QCommandLineOption langOption(QStringList() << "lang",
        "UI language code (e.g. zh-CN, en-US, auto).", "lang", "auto");
    parser.addOption(langOption);

    parser.process(app);

    master_i18n::initLanguage(QString(), parser.value(langOption));

    QString pipeName = parser.value(pipeOption);
    if (pipeName.isEmpty()) {
        pipeName = "3dmaster_quicklook";
    }

    bool timeoutOk = false;
    int idleTimeoutSec = parser.value(idleTimeoutOption).toInt(&timeoutOk);
    if (!timeoutOk || idleTimeoutSec < 0) {
        idleTimeoutSec = 600; // 默认 10 分钟
    }

    qInfo() << "[3dmaster-preview] Starting with pipeName:" << pipeName << "idleTimeout:" << idleTimeoutSec << "s";

    PreviewWindow window;
    IpcServer ipcServer(pipeName);

    // 活跃状态与附着跟踪
    auto lastActivityTime = std::make_shared<qint64>(QDateTime::currentMSecsSinceEpoch());
    auto isAttached = std::make_shared<bool>(false);

    auto recordActivity = [lastActivityTime]() {
        *lastActivityTime = QDateTime::currentMSecsSinceEpoch();
    };

    QObject::connect(&ipcServer, &IpcServer::sigActivity, recordActivity);

    // 绑定 IPC 事件与视窗动作
    QObject::connect(&ipcServer, &IpcServer::sigAttachHwnd, &window, [&window, &ipcServer, isAttached, recordActivity](quint64 gen, quint64 hwndVal) {
        HWND parentHwnd = reinterpret_cast<HWND>(hwndVal);
        const bool attached = window.attachTo(parentHwnd);
        if (attached) {
            *isAttached = true;
        }
        recordActivity();
        ipcServer.sendAttached(gen, attached);
    });

    QObject::connect(&ipcServer, &IpcServer::sigLoadModel, &window, [&window, recordActivity](uint64_t genId, const QString& path) {
        recordActivity();
        window.loadModel(genId, path);
    });

    QObject::connect(&ipcServer, &IpcServer::sigResize, &window, [&window, recordActivity](int w, int h) {
        recordActivity();
        window.resizeTo(w, h);
    });

    QObject::connect(&ipcServer, &IpcServer::sigClearDoc, &window, [&window, isAttached, recordActivity]() {
        recordActivity();
        *isAttached = false;
        window.clearDoc();
    });

    QObject::connect(&ipcServer, &IpcServer::sigQuit, &app, &QApplication::quit);

    QObject::connect(&window, &PreviewWindow::sigModelLoadFinished, &ipcServer, [&ipcServer, recordActivity](uint64_t genId, bool ok, const QString& err) {
        recordActivity();
        ipcServer.sendLoaded(genId, ok, err);
    });

    // 启动 2 秒周期定时器，检测无附着状态下的空闲超时自退 (0 表示禁用)
    QTimer idleTimer;
    if (idleTimeoutSec > 0) {
        QObject::connect(&idleTimer, &QTimer::timeout, [&app, lastActivityTime, isAttached, idleTimeoutSec]() {
            qint64 now = QDateTime::currentMSecsSinceEpoch();
            qint64 elapsedSec = (now - *lastActivityTime) / 1000;

            // 仅在无客户端附着（未 ATTACH 或已 CLEAR）且超时时退出
            if (!(*isAttached) && elapsedSec >= idleTimeoutSec) {
                qInfo() << "[3dmaster-preview] Idle timeout reached (" << elapsedSec << "s >= " << idleTimeoutSec << "s with no active client). Quitting cleanly.";
                app.quit();
            }
        });
        idleTimer.start(2000);
    }

    if (!ipcServer.start()) {
        qCritical() << "[3dmaster-preview] Failed to start IPC Server on pipe:" << pipeName;
        return -1;
    }

    // 若命令行传入了初始 parent
    if (parser.isSet(parentHwndOption)) {
        bool ok = false;
        quint64 parentVal = parser.value(parentHwndOption).toULongLong(&ok, 0);
        if (ok && parentVal != 0 && window.attachTo(reinterpret_cast<HWND>(parentVal))) {
            *isAttached = true;
            recordActivity();
        }
    }

    return app.exec();
}
