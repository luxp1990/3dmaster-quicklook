#include "ipc_server.h"
#include <QDebug>

#ifndef THREEDMASTER_VERSION
#define THREEDMASTER_VERSION "unknown"
#endif

IpcServer::IpcServer(const QString& pipeName, QObject* parent)
    : QObject(parent), m_pipeName(pipeName) {
}

IpcServer::~IpcServer() {
    stop();
}

bool IpcServer::start() {
    stop();

    // Clean up any stale pipe instance
    QLocalServer::removeServer(m_pipeName);

    m_server = new QLocalServer(this);
    connect(m_server, &QLocalServer::newConnection, this, &IpcServer::onNewConnection);

    if (!m_server->listen(m_pipeName)) {
        qWarning() << "[IpcServer] Failed to listen on named pipe:" << m_pipeName << m_server->errorString();
        return false;
    }

    qInfo() << "[IpcServer] Listening on pipe:" << m_pipeName;
    return true;
}

void IpcServer::stop() {
    m_buffer.clear();
    if (m_clientSocket) {
        m_clientSocket->disconnect();
        m_clientSocket->close();
        m_clientSocket->deleteLater();
        m_clientSocket = nullptr;
    }
    if (m_server) {
        m_server->close();
        m_server->deleteLater();
        m_server = nullptr;
    }
    QLocalServer::removeServer(m_pipeName);
}

void IpcServer::onNewConnection() {
    QLocalSocket* sock = m_server->nextPendingConnection();
    if (!sock) return;

    qInfo() << "[IpcServer] New client connection accepted.";
    m_buffer.clear();

    // If we already have a client socket, close old one
    if (m_clientSocket) {
        m_clientSocket->disconnect();
        m_clientSocket->close();
        m_clientSocket->deleteLater();
        m_clientSocket = nullptr;
        emit sigClearDoc();
    }

    m_clientSocket = sock;
    connect(m_clientSocket, &QLocalSocket::disconnected, this, &IpcServer::onSocketDisconnected);
    connect(m_clientSocket, &QLocalSocket::readyRead, this, &IpcServer::onReadyRead);
    emit sigActivity();
}

void IpcServer::onSocketDisconnected() {
    if (!m_clientSocket || sender() != m_clientSocket) return;
    qInfo() << "[IpcServer] Client socket disconnected.";
    m_buffer.clear();
    if (m_clientSocket) {
        m_clientSocket->deleteLater();
        m_clientSocket = nullptr;
        emit sigClearDoc(); // cancel and detach BEFORE accepting subsequent work
    }
}

void IpcServer::onReadyRead() {
    if (!m_clientSocket || sender() != m_clientSocket) return;

    constexpr int kMaxBufferBytes = 64 * 1024;
    m_buffer.append(m_clientSocket->readAll());

    int newlineIdx;
    while ((newlineIdx = m_buffer.indexOf('\n')) != -1) {
        QByteArray lineBytes = m_buffer.left(newlineIdx);
        m_buffer.remove(0, newlineIdx + 1);

        if (lineBytes.size() > kMaxBufferBytes) {
            qWarning() << "[IpcServer] Command line exceeded" << kMaxBufferBytes << "bytes, dropping.";
            continue;
        }

        QString line = QString::fromUtf8(lineBytes).trimmed();
        if (!line.isEmpty()) {
            processCommandLine(line);
        }
    }

    if (m_buffer.size() > kMaxBufferBytes) {
        qWarning() << "[IpcServer] Receive buffer exceeded" << kMaxBufferBytes << "bytes without newline, dropping partial line.";
        m_buffer.clear();
    }
}

void IpcServer::processCommandLine(const QString& line) {
    qDebug() << "[IpcServer] Recv command:" << line;
    emit sigActivity();

    QStringList tokens = line.split(' ', Qt::SkipEmptyParts);
    if (tokens.isEmpty()) return;

    const QString cmd = tokens[0].toUpper();

    if (cmd == "ATTACH") {
        // Older protocol clients use ATTACH <hwnd> and expect an untagged reply.
        if (tokens.size() == 2 || tokens.size() == 3) {
            bool genOk = true, hwndOk = false;
            const quint64 gen = tokens.size() == 3 ? tokens[1].toULongLong(&genOk, 10) : 0;
            const quint64 hwnd = tokens.last().toULongLong(&hwndOk, 0);
            if (genOk && hwndOk) emit sigAttachHwnd(gen, hwnd);
            else sendAttached(gen, false);
        }
    } else if (cmd == "LOAD") {
        // Syntax: LOAD <generationId> <filePath...>
        if (tokens.size() >= 3) {
            bool ok = false;
            uint64_t genId = tokens[1].toULongLong(&ok, 10);
            int pathStart = line.indexOf(tokens[1]) + tokens[1].length();
            QString path = line.mid(pathStart).trimmed();
            if (ok && !path.isEmpty()) {
                emit sigLoadModel(genId, path);
            }
        }
    } else if (cmd == "RESIZE") {
        if (tokens.size() >= 3) {
            bool wOk = false, hOk = false;
            const int w = tokens[1].toInt(&wOk);
            const int h = tokens[2].toInt(&hOk);
            // Preview windows are far below this; reject parse failures, zeros,
            // negatives, and oversized values before they reach window geometry.
            constexpr int kMaxResize = 16384;
            if (wOk && hOk && w > 0 && h > 0 && w <= kMaxResize && h <= kMaxResize) {
                emit sigResize(w, h);
            } else {
                qWarning() << "[IpcServer] Ignoring invalid RESIZE:" << line;
            }
        }
    } else if (cmd == "CLEAR") {
        emit sigClearDoc();
        sendCleared();
    } else if (cmd == "PING") {
        sendPong();
    } else if (cmd == "VERSION") {
        sendVersion();
    } else if (cmd == "QUIT") {
        emit sigQuit();
    }
}

void IpcServer::sendAttached(quint64 gen, bool ok) {
    if (m_clientSocket && m_clientSocket->isValid()) {
        QString msg = ok ? "ATTACHED" : "ATTACH_FAILED";
        if (gen) msg += QString(" %1").arg(gen);
        msg += QLatin1Char('\n');
        m_clientSocket->write(msg.toUtf8());
        m_clientSocket->flush();
    }
}

void IpcServer::sendLoaded(uint64_t genId, bool ok, const QString& errorMsg) {
    if (m_clientSocket && m_clientSocket->isValid()) {
        QString msg;
        if (ok) {
            msg = QString("LOADED %1 OK\n").arg(genId);
        } else {
            // 行协议：错误文本里的换行必须剥掉，否则会把一帧顶成两帧
            QString safeError = errorMsg;
            safeError.replace('\r', ' ').replace('\n', ' ');
            msg = QString("LOADED %1 ERROR %2\n").arg(genId).arg(safeError);
        }
        m_clientSocket->write(msg.toUtf8());
        m_clientSocket->flush();
    }
}

void IpcServer::sendCleared() {
    if (m_clientSocket && m_clientSocket->isValid()) {
        m_clientSocket->write("CLEARED\n");
        m_clientSocket->flush();
    }
}

void IpcServer::sendPong() {
    if (m_clientSocket && m_clientSocket->isValid()) {
        m_clientSocket->write("PONG\n");
        m_clientSocket->flush();
    }
}

void IpcServer::sendVersion() {
    if (m_clientSocket && m_clientSocket->isValid()) {
        QString msg = QString("VERSION %1\n").arg(QString::fromUtf8(THREEDMASTER_VERSION));
        m_clientSocket->write(msg.toUtf8());
        m_clientSocket->flush();
    }
}
