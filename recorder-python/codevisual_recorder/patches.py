"""Small additions to well-known libraries, made in memory right after Python loads them.

Each one starts with the name of the library file. A library that the app does not use is never loaded.
"""

import sys

from . import frameworks, libraries

ALL = {**frameworks.PATCHES, **libraries.PATCHES}


def install():
    """Libraries that were loaded before the Recorder get their addition now."""
    for name, patch in ALL.items():
        if name in sys.modules:
            _apply(patch, sys.modules[name])


def apply_after_loading(name, loader):
    load = loader.exec_module

    def exec_module(module):
        load(module)
        _apply(ALL[name], module)

    loader.exec_module = exec_module


def _apply(patch, module):
    try:
        patch(module)
    except Exception:
        pass  # Another version of the library. Then these steps are missing, and the app works as always.
