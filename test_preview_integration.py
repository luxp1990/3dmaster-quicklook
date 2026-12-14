"""Run the packaged Windows preview IPC test, including a rapid model switch."""

from smoke_test import main


if __name__ == "__main__":
    raise SystemExit(main(integration=True))
