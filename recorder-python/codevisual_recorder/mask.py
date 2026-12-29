"""Replaces passwords, tokens and similar values with **** before they leave the app. The same rules as SecretMask.cs."""

import re

HIDDEN = "****"

# When in doubt, mask: hiding "footprint" by mistake is fine, showing a password is not.
_SECRET_WORDS = (
    "password", "passwd", "pwd", "token", "secret", "otp", "apikey", "authorization", "cookie",
    "credential", "connectionstring", "cvv", "plaintext", "ciphertext", "passphrase", "privatekey",
)

# A function or file with one of these words, or a word from above, works with secrets.
_SECRET_WORK = ("encrypt", "decrypt", "crypto", "cipher", "hash")

_NAMES = (
    r"password|passwd|pwd|token|secret|otp|api[_-]?key|authorization|cookie|credential|connection[_-]?string"
    r"|cvv|plain[_-]?text|cipher[_-]?text|passphrase|private[_-]?key"
)
_BEARER = re.compile(r"\b(Bearer|Basic)\s+[A-Za-z0-9\-._~+/]{6,}=*", re.I)
_JSON_WEB_TOKEN = re.compile(r"\beyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+(\.[A-Za-z0-9_-]*)?")
_NAME_AND_VALUE = re.compile(
    r"""([\w-]*(?:""" + _NAMES + r""")[\w-]*\\?["']?\s*[:=]\s*)(\\?"[^"]*"|'[^']*'|[^\s,;&}"']+)""", re.I)
# postgresql://user:password@host
_IN_ADDRESS = re.compile(r"(\w+://[^\s:/@]+:)[^\s@/]+@")


def is_secret_name(name):
    plain = re.sub(r"[_\- ]", "", str(name)).lower()
    return any(word in plain for word in _SECRET_WORDS)


def works_with_secrets(owner, function):
    """A function such as passwords.verify can get a password under any name, so all its texts are hidden."""
    name = re.split(r"[/\\]", owner)[-1] + "." + function
    return is_secret_name(name) or any(word in name.lower() for word in _SECRET_WORK)


def text(value):
    """Finds secrets inside longer text, for example "password=abc"."""
    value = _BEARER.sub(lambda m: f"{m.group(1)} {HIDDEN}", value)
    value = _JSON_WEB_TOKEN.sub(HIDDEN, value)
    value = _IN_ADDRESS.sub(lambda m: f"{m.group(1)}{HIDDEN}@", value)
    return _NAME_AND_VALUE.sub(_hide_value, value)


def _hide_value(match):
    # Keep the quotes, so JSON and code stay well formed.
    value = match.group(2)
    bare = value.lstrip("\\")
    quote = value[: 2 if value.startswith("\\") else 1] if bare[:1] in ("'", '"') else ""
    return f"{match.group(1)}{quote}{HIDDEN}{quote}"


def everything(data):
    """Hides every text and number. Yes, no and empty stay readable."""
    if isinstance(data, dict):
        return {key: everything(value) for key, value in data.items()}
    if isinstance(data, list):
        return [everything(value) for value in data]
    return data if data is None or isinstance(data, bool) else HIDDEN
