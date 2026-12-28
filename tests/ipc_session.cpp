#include "ipc_server.h"
#include <QCoreApplication>
#include <QElapsedTimer>
#include <QLocalSocket>
#include <QThread>
#include <QUuid>
#include <cstdio>

template <class F> bool until(F done) {
    QElapsedTimer timer;
    timer.start();
    while (!done() && timer.elapsed() < 3000) {
        QCoreApplication::processEvents();
        QThread::msleep(1);
    }
    return done();
}

int main(int argc, char** argv) {
    QCoreApplication app(argc, argv);
    const QString name = "quicklook_session_" + QUuid::createUuid().toString(QUuid::Id128);
    IpcServer server(name);
    if (!server.start()) return 1;
    int clears = 0, loads = 0, resizes = 0, lastW = -1, lastH = -1;
    QObject::connect(&server, &IpcServer::sigClearDoc, [&] { ++clears; });
    QObject::connect(&server, &IpcServer::sigAttachHwnd, [&](quint64 gen, quint64 hwnd) {
        server.sendAttached(gen, hwnd != 0);
    });
    QObject::connect(&server, &IpcServer::sigLoadModel, [&](uint64_t gen, const QString&) {
        ++loads; server.sendLoaded(gen, true);
    });
    QObject::connect(&server, &IpcServer::sigResize, [&](int w, int h) {
        ++resizes; lastW = w; lastH = h;
    });
    auto expect = [&](QLocalSocket& socket, QByteArray command, QByteArray reply) {
        if (socket.write(command) < 0) return false;
        socket.flush();
        return until([&] { return socket.canReadLine(); }) && socket.readLine() == reply;
    };
    auto sendOnly = [&](QLocalSocket& socket, QByteArray command) {
        if (socket.write(command) < 0) return false;
        socket.flush();
        QCoreApplication::processEvents();
        return true;
    };
    QLocalSocket oldClient, next;
    oldClient.connectToServer(name);
    if (!until([&] { return oldClient.state() == QLocalSocket::ConnectedState; })) return 2;
    if (!expect(oldClient, "ATTACH 11 0\n", "ATTACH_FAILED 11\n")) return 3;
    if (!expect(oldClient, "LOAD 11 fixture\n", "LOADED 11 OK\n")) return 4;
    next.connectToServer(name);
    if (!until([&] { return next.state() == QLocalSocket::ConnectedState && clears == 1; })) return 5;
    oldClient.abort(); // old-disconnected must not clear the new owner
    if (!expect(next, "ATTACH 12 1\n", "ATTACHED 12\n")) return 6;
    if (!expect(next, "LOAD 12 fixture\n", "LOADED 12 OK\n") || clears != 1 || loads != 2) return 7;
    if (!sendOnly(next, "RESIZE 800 600\n") || !until([&] { return resizes == 1; }) || lastW != 800 || lastH != 600) return 10;
    if (!sendOnly(next, "RESIZE -1 600\n")) return 11;
    if (!sendOnly(next, "RESIZE 0 10\n")) return 12;
    if (!sendOnly(next, "RESIZE 10 0\n")) return 13;
    if (!sendOnly(next, "RESIZE 20000 10\n")) return 14;
    if (!sendOnly(next, "RESIZE abc 10\n")) return 15;
    if (!expect(next, "PING\n", "PONG\n") || resizes != 1) return 16;
    if (!sendOnly(next, "RESIZE 16384 16384\n") || !until([&] { return resizes == 2; }) || lastW != 16384 || lastH != 16384) return 17;
    if (!expect(next, "ATTACH 0\n", "ATTACH_FAILED\n")) return 8;
    next.abort();
    if (!until([&] { return clears == 2; })) return 9;
    puts("Socket replacement, current disconnect cleanup, tagged/legacy replies and RESIZE bounds passed");
    return 0;
}
