// End-to-end: a real parent HWND is attached, then the pipe disappears with no CLEAR.
#include <QCoreApplication>
#include <QElapsedTimer>
#include <QLocalSocket>
#include <QProcess>
#include <QThread>
#include <QUuid>
#include <windows.h>
#include <cstdio>

template <class F> bool waitFor(F done, int ms) {
    QElapsedTimer clock;
    clock.start();
    while (!done() && clock.elapsed() < ms) {
        QCoreApplication::processEvents();
        QThread::msleep(5);
    }
    return done();
}

int main(int argc, char** argv) {
    QCoreApplication app(argc, argv);
    if (argc != 3) return 1;
    const HWND parent = CreateWindowExW(0, L"STATIC", L"QuickLook disposable test host",
        WS_POPUP, 0, 0, 640, 480, nullptr, nullptr, GetModuleHandleW(nullptr), nullptr);
    if (!parent) return 2;
    const QString pipe = "quicklook_idle_" + QUuid::createUuid().toString(QUuid::Id128);
    QProcess daemon;
    daemon.start(app.arguments()[1], {"--pipe", pipe, "--idle-timeout", "2"});
    if (!daemon.waitForStarted(5000)) return 3;

    int result = [&] {
        QLocalSocket peer;
        bool connected = waitFor([&] {
            if (peer.state() == QLocalSocket::ConnectedState) return true;
            if (peer.state() == QLocalSocket::UnconnectedState) peer.connectToServer(pipe);
            return peer.state() == QLocalSocket::ConnectedState;
        }, 12000);
        if (!connected) return 4;
        auto expect = [&](QByteArray request, QByteArray reply) {
            peer.write(request);
            peer.flush();
            if (!waitFor([&] { return peer.canReadLine(); }, 10000)) return false;
            return peer.readLine() == reply;
        };
        if (!expect("ATTACH 7 " + QByteArray::number(reinterpret_cast<quintptr>(parent)) + "\n", "ATTACHED 7\n")) return 5;
        if (!expect("LOAD 7 " + app.arguments()[2].toUtf8() + "\n", "LOADED 7 OK\n")) return 6;
        if (GetWindow(parent, GW_CHILD) == nullptr) return 7;
        peer.abort(); // no CLEAR or QUIT
        if (!waitFor([&] { return GetWindow(parent, GW_CHILD) == nullptr; }, 1500)) return 8;
        if (!waitFor([&] { return daemon.state() == QProcess::NotRunning; }, 9000)) return 9;
        return daemon.exitStatus() == QProcess::NormalExit && daemon.exitCode() == 0 ? 0 : 10;
    }();
    if (daemon.state() != QProcess::NotRunning) { daemon.kill(); daemon.waitForFinished(2000); }
    DestroyWindow(parent);
    if (result) std::fprintf(stderr, "Idle disconnect stage failed: %d\n", result);
    return result;
}
