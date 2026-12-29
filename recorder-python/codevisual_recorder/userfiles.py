"""Tells whether code belongs to the user's own project or to a library."""

import os
import sys

_LIBRARY_FOLDERS = {"site-packages", "dist-packages", ".venv", "venv", "node_modules", "__pycache__"}

_app = _root = None
_known = {}


def set_folders(app, root):
    """app is where the app runs. root is the whole project around it."""
    global _app, _root
    _app, _root = _clean(app), _clean(root)
    _known.clear()


def is_user_file(path):
    if not path or _root is None:
        return False
    known = _known.get(path)
    if known is None:
        known = _known[path] = _check(_clean(path))
    return known


def is_user_class(kind):
    module = sys.modules.get(kind.__module__)
    return is_user_file(getattr(module, "__file__", None))


def short_path(path):
    """For example "services/orders.py"."""
    path = _clean(path)
    folder = _app if _inside(path, _app) else _root
    return os.path.relpath(path, folder).replace("\\", "/")


def _check(path):
    if not path.endswith(".py") or not _inside(path, _root):
        return False
    folders = os.path.relpath(path, _root).replace("\\", "/").split("/")[:-1]
    if any(folder.lower() in _LIBRARY_FOLDERS for folder in folders):
        return False
    # A virtual environment can have any name, but it always has this file.
    folder = _root
    for name in folders:
        folder = os.path.join(folder, name)
        if os.path.isfile(os.path.join(folder, "pyvenv.cfg")):
            return False
    return True


def _inside(path, folder):
    return os.path.normcase(path).startswith(os.path.normcase(folder).rstrip("\\/") + os.sep)


def _clean(path):
    return os.path.abspath(path)
