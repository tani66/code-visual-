"""Runs a Python backend together with Code Visual, without changing anything in its folder.

    python start.py C:\\path\\to\\main.py

Use the Python of the project, so the app finds its packages. run-with-code-visual.ps1 does all of this for you.
"""

import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
# Code Visual never runs together with a real server. It is only for the computer of a developer.
_REAL_SERVER = {"production", "prod", "staging", "live"}
_ENVIRONMENT_NAMES = ("ENV", "ENVIRONMENT", "APP_ENV", "PYTHON_ENV", "FLASK_ENV", "FASTAPI_ENV", "DJANGO_ENV")


def main():
    if sys.version_info < (3, 8):
        stop("Code Visual needs Python 3.8 or later. This is Python " + sys.version.split()[0])
    if len(sys.argv) < 2 or not os.path.isfile(sys.argv[1]):
        stop("Say which file starts your backend, for example: python start.py C:\\project\\main.py")

    sys.path[:] = [p for p in sys.path if os.path.abspath(p or ".") != HERE]
    sys.path.insert(0, HERE)
    import find_app
    app = find_app.look(sys.argv[1])
    if app is None:
        stop("No FastAPI, Flask or Django app was found in this file.")

    os.chdir(app["folder"])
    record(app, find_app.project_of(app["file"]))
    # From here on Python must find the project's files first, as if we were not here.
    sys.path.remove(HERE)
    for folder in {app["folder"], os.path.dirname(app["file"]) if app["kind"] == "script" else app["folder"]}:
        sys.path.insert(0, folder)
    start(app)


def record(app, project):
    found = next((name for name in _ENVIRONMENT_NAMES if os.environ.get(name, "").lower() in _REAL_SERVER), None)
    if found:
        print(f"Code Visual is off, because {found} is {os.environ[found]}.", flush=True)
        return
    from codevisual_recorder import patches, rewrite, send, userfiles
    userfiles.set_folders(app["folder"], project)
    rewrite.install()
    patches.install()
    send.start(app["name"], app["folder"])
    print("Code Visual is recording this app.", flush=True)


def start(app):
    kind, file, port = app["kind"], app["file"], app["port"]
    if kind == "script":
        run_file(file, [file])
    elif kind == "django":
        need("django", "Django")
        # --noreload: the second program that Django starts to watch for changes would not have the Recorder.
        run_file(file, [file, "runserver", "--noreload", str(port)])
    elif app["framework"] == "Flask":
        need("flask", "Flask")
        sys.argv = ["flask", "--app", app["target"], "run", "--no-reload", "--port", str(port)]
        from flask.cli import main as flask
        flask()
    else:
        need(app["framework"].lower(), app["framework"])
        need("uvicorn", "uvicorn")
        import uvicorn
        uvicorn.run(app["target"], host="127.0.0.1", port=port, factory=kind == "factory")


def run_file(path, arguments):
    """The same as "python main.py", but with our line in the functions of the file."""
    import types
    code = sys.modules["codevisual_recorder.rewrite"].read(path) if "codevisual_recorder.rewrite" in sys.modules else compile(open(path, "rb").read(), path, "exec")
    sys.argv = arguments
    main_file = types.ModuleType("__main__")
    main_file.__file__ = path
    main_file.__builtins__ = __builtins__
    sys.modules["__main__"] = main_file
    exec(code, main_file.__dict__)


def need(module, name):
    import importlib.util
    if importlib.util.find_spec(module) is None:
        stop(f"{name} is not installed for this Python: {sys.executable}\n"
             "If your project has its own environment, it must be in a folder named .venv or venv.\n"
             "To make one, open a terminal in the project folder and run:\n"
             "    py -m venv .venv\n"
             "    .venv\\Scripts\\pip install -r requirements.txt")


def stop(text):
    print("\n" + text, flush=True)
    sys.exit(1)


if __name__ == "__main__":
    main()
