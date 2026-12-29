"""Finds out from a Python file how to start the backend in it. The file is only read, never run."""

import ast
import os
import re

FRAMEWORKS = {"FastAPI": "FastAPI", "Flask": "Flask", "Starlette": "Starlette"}
_PORTS = {"FastAPI": 8000, "Starlette": 8000, "Django": 8000, "Flask": 5000}
_SERVERS = {"app", "application", "server", "socketio", "api"}
# The project ends at the folder that has one of these.
_PROJECT_FILES = {".git", "pyproject.toml", "requirements.txt", "setup.py", "Pipfile", "poetry.lock", "uv.lock"}
_COMMON_FOLDERS = {"backend", "app", "src", "api", "server", "service", "python", "web"}
_MOST_PARENTS = 6


def look(path, tree=None):
    """How to start the backend in this file, or None if there is none.

    kind    django, script (the file starts its own server), app (a variable) or factory (a function that makes the app)
    folder  where the app runs, as its imports need it
    """
    path = os.path.abspath(path)
    if tree is None:
        with open(path, "rb") as file:
            tree = ast.parse(file.read(), path)

    if os.path.basename(path) == "manage.py":
        return _result("django", "Django", path, os.path.dirname(path), None, 8000) if "DJANGO_SETTINGS_MODULE" in ast.dump(tree) else None

    kind, framework, name = _find_app(tree)
    server = _find_server(tree)
    if server:
        library, port = server
        framework = framework or ("FastAPI" if library == "uvicorn" else "Flask")
        kind = "script"
    elif kind:
        port = _PORTS[framework]
    else:
        return None

    folder = _find_folder(path, tree)
    module = os.path.relpath(path, folder)[:-3].replace("\\", "/").replace("/", ".")
    if module.endswith(".__init__"):
        module = module[:-9]
    return _result(kind, framework, path, folder, f"{module}:{name}", port)


def project_of(path):
    """The top folder of the project that a file belongs to."""
    top = folder = os.path.dirname(os.path.abspath(path))
    for parent in _parents(folder):
        if _PROJECT_FILES & set(os.listdir(parent)):
            top = parent
    return top


def _result(kind, framework, path, folder, target, port):
    name = os.path.basename(folder)
    if name.lower() in _COMMON_FOLDERS:
        name = f"{os.path.basename(os.path.dirname(folder))} {name}"
    return {"kind": kind, "framework": framework, "file": path, "folder": folder, "target": target, "port": port, "name": name}


def _find_app(tree):
    """app = FastAPI(), or a function that makes and returns one."""
    for node in _outer(tree.body):
        value, targets = getattr(node, "value", None), getattr(node, "targets", [getattr(node, "target", None)])
        if isinstance(node, (ast.Assign, ast.AnnAssign)) and _framework(value) and isinstance(targets[0], ast.Name):
            return "app", _framework(value), targets[0].id
    for node in tree.body:
        if isinstance(node, ast.FunctionDef) and not _needs_values(node):
            made = next((_framework(n) for n in ast.walk(node) if _framework(n)), None)
            if made and any(isinstance(n, ast.Return) and n.value is not None for n in ast.walk(node)):
                return "factory", made, node.name
    return None, None, None


def _outer(body):
    """Statements outside of functions and classes, also inside "if" and "try"."""
    for node in body:
        yield node
        if isinstance(node, (ast.If, ast.Try, ast.With)):
            yield from _outer(node.body)


def _framework(node):
    if not isinstance(node, ast.Call):
        return None
    name = node.func.attr if isinstance(node.func, ast.Attribute) else getattr(node.func, "id", None)
    return FRAMEWORKS.get(name)


def _needs_values(function):
    given = function.args
    return len(given.args) + len(given.posonlyargs) > len(given.defaults) or any(d is None for d in given.kw_defaults)


def _find_server(tree):
    """uvicorn.run(...) or app.run(...) in a file that starts itself. Gives the library and the port."""
    if not any(isinstance(node, ast.If) and "__main__" in ast.dump(node.test) for node in tree.body):
        return None
    known = {t.id for n in _outer(tree.body) if isinstance(n, ast.Assign) for t in n.targets if isinstance(t, ast.Name)}
    known |= {(a.asname or a.name) for n in ast.walk(tree) if isinstance(n, ast.ImportFrom) for a in n.names}
    for node in ast.walk(tree):
        if not (isinstance(node, ast.Call) and isinstance(node.func, ast.Attribute) and node.func.attr == "run" and isinstance(node.func.value, ast.Name)):
            continue
        owner = node.func.value.id
        if owner == "uvicorn":
            return "uvicorn", _port(node, 8000)
        if owner in _SERVERS and (owner in known or _made_inside(tree, owner)):
            return "app", _port(node, 5000)
    return None


def _made_inside(tree, name):
    return any(isinstance(n, ast.Assign) and any(isinstance(t, ast.Name) and t.id == name for t in n.targets) for n in ast.walk(tree))


def _port(call, usual):
    """port=8080, or the fallback in port=int(os.getenv("PORT", 8080))."""
    for keyword in call.keywords:
        if keyword.arg == "port":
            for node in ast.walk(keyword.value):
                if isinstance(node, ast.Constant) and re.fullmatch(r"\d{2,5}", str(node.value)):
                    return int(node.value)
    return usual


def _find_folder(path, tree):
    """The folder from which the imports of this file work. "from app.models import Order" needs the folder that holds "app"."""
    folder = os.path.dirname(path)
    names, up = set(), 0
    for node in ast.walk(tree):
        if isinstance(node, ast.Import):
            names |= {alias.name.split(".")[0] for alias in node.names}
        elif isinstance(node, ast.ImportFrom):
            up = max(up, node.level)
            if node.level == 0 and node.module:
                names.add(node.module.split(".")[0])
        elif isinstance(node, ast.Call) and "run" in ast.dump(node.func):
            names |= {a.value.split(":")[0].split(".")[0] for a in node.args if isinstance(a, ast.Constant) and isinstance(a.value, str) and ":" in a.value}

    folders = [folder, *_parents(folder)]
    # "from .models import Order" only works inside a package, so its folder must be one higher.
    if os.path.basename(path) == "__init__.py":
        up = max(up, 1)
    folders = folders[min(up, len(folders) - 1):]
    return max(folders, key=lambda f: sum(_has_module(f, name) for name in names))


def _has_module(folder, name):
    inner = os.path.join(folder, name)
    return os.path.isfile(inner + ".py") or os.path.isdir(inner) and any(n.endswith(".py") for n in os.listdir(inner))


def _parents(folder):
    """The folders above, up to the top of the project."""
    home = os.path.normcase(os.path.expanduser("~"))
    for _ in range(_MOST_PARENTS):
        if ".git" in os.listdir(folder):
            return
        parent = os.path.dirname(folder)
        if parent == folder or os.path.normcase(parent) == home or os.path.dirname(parent) == parent:
            return
        folder = parent
        yield folder
