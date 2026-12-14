#include "preview_window.h"
#include <QApplication>
#include <QTimer>

int main(int argc, char** argv) {
    QApplication app(argc, argv);
    if (app.arguments().size() != 2) return 2;
    const QString path = app.arguments().at(1);
    PreviewWindow window;
    int results = 0;
    QObject::connect(&window, &PreviewWindow::sigModelLoadFinished, &app,
        [&](quint64 id, bool ok, const QString&) {
            if (++results != 1 || id != 3 || !ok) app.exit(1);
            else QTimer::singleShot(150, &app, &QApplication::quit);
        });
    window.loadModel(1, path);
    window.loadModel(2, path + ".missing");
    window.clearDoc();
    window.loadModel(3, path);
    QTimer::singleShot(8000, &app, [&] { app.exit(2); });
    return app.exec();
}
