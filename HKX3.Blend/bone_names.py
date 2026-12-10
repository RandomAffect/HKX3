# SPDX-License-Identifier: GPL-3.0-only

"""Map authored bone names to unique Blender names and recover authored edits."""

import re
from collections.abc import Iterable
from dataclasses import dataclass


# Blender 5.2 stores Bone.name in a 64-byte, NUL-terminated buffer.
_NAME_BYTES = 63
_SEPARATORS = " ._-"
_LETTER = re.compile(r"(?<![^ ._-])([LRlr])(?=$|[ ._\[\-])")
_LETTER_SUFFIX = re.compile(r"[ ._-]([LRlr])(?=(?:\.[0-9]+)?$)")
_COMPACT_PREFIX = re.compile(r"^([LRlr])(?=[A-Z][a-z])")
_SIDE_WORD = re.compile(r"left|right", re.IGNORECASE)
_ALIAS = re.compile(r" \[([^\[\]]+)\]$")
_BRACKETED_SUFFIX = re.compile(r" ?\[[^\[\]]+\][0-9]*$")
_NUMBER_SUFFIX = re.compile(r"\.[0-9]+$")
_DISPLAY_SIDE = re.compile(r"\.([LRlr])(\.[0-9]+)?$")


@dataclass(frozen=True)
class _SideParts:
    prefix: str
    before_token: str
    token: str
    after_token: str
    suffix: str
    alias_side: str
    alias_end: str

    @property
    def stem(self) -> str:
        return self.prefix + self.suffix


def _side_token(name: str, label: str) -> tuple[int, int] | None:
    suffix = _LETTER_SUFFIX.search(name) or _LETTER_SUFFIX.search(label)
    if suffix:
        return suffix.span(1)

    candidates = [match.span(1) for match in _LETTER.finditer(label)]
    for match in _SIDE_WORD.finditer(label):
        start, end = match.span()
        left_boundary = start == 0 or not label[start - 1].isalnum() or (
            label[start - 1].islower() and label[start].isupper()
        )
        right_boundary = end == len(label) or not label[end].isalnum() or (
            label[end - 1].islower() and label[end].isupper()
        )
        if left_boundary and right_boundary:
            candidates.append((start, end))
    if not candidates and (prefix := _COMPACT_PREFIX.match(label)):
        return prefix.span(1)
    return candidates[0] if len(candidates) == 1 else None


def _split_side(name: str) -> _SideParts | None:
    alias = _ALIAS.search(name)
    label = name[:alias.start()] if alias else name
    span = _side_token(name, label)
    if span is None:
        return None

    start, end = span
    prefix, token, suffix = name[:start], name[start:end], name[end:]
    before_token = after_token = ""
    following_separator = bool(suffix) and suffix[0] in _SEPARATORS
    trailing_number = _NUMBER_SUFFIX.fullmatch(suffix)
    if prefix and prefix[-1] in _SEPARATORS and (
        end == len(label) or trailing_number or not following_separator
    ):
        prefix, before_token = prefix[:-1], prefix[-1]
    elif following_separator and not trailing_number:
        after_token, suffix = suffix[0], suffix[1:]

    # Skyrim's NPC names can carry a second side marker in a bracketed alias.
    alias_side = alias_end = ""
    if alias and alias.start(1) >= end:
        code = alias[1]
        if len(code) > 1 and code[0].upper() == token[0].upper():
            alias_side, alias_end = code[0], code[1:] + "]"
            suffix = suffix[:-len(code) - 1] + alias_end

    if not prefix and not suffix:
        return None
    return _SideParts(prefix, before_token, token, after_token, suffix, alias_side, alias_end)


def _fit_name(stem: str, suffix: str) -> str:
    encoded = stem.replace("\0", "\ufffd").encode("utf-8")
    available = _NAME_BYTES - len(suffix)
    # Encoding succeeded, so decoding can only omit an incomplete trailing character.
    return encoded[:available].decode("utf-8", "ignore") + suffix


def _stem_and_side(name: str | None) -> tuple[str, str]:
    if name and (parts := _split_side(name)):
        return parts.stem, f".{parts.token[0].upper()}"
    return name or "Bone", ""


def blender_bone_names(authored_names: Iterable[str | None]) -> list[str]:
    """Return a unique display name per source slot with paired mirror suffixes."""
    groups = {}
    result = []
    for index, authored in enumerate(authored_names):
        stem, side = _stem_and_side(authored)
        groups.setdefault((stem, bool(side)), {}).setdefault(side, []).append(index)
        result.append("")

    def side_suffixes(sided):
        return (".L", ".R") if sided else ("",)

    reserved = {_fit_name(stem, side) for stem, sided in groups for side in side_suffixes(sided)}
    used = set()
    for (stem, sided), slots in groups.items():
        number = 0
        for occurrence in range(max(map(len, slots.values()))):
            while True:
                ordinal = f".{number:03d}" if number else ""
                names = {side: _fit_name(stem, ordinal + side) for side in side_suffixes(sided)}
                # Reserve both sides so a collision after truncation cannot invent a pair.
                if used.isdisjoint(names.values()) and (not number or reserved.isdisjoint(names.values())):
                    break
                number += 1
            for side, indices in slots.items():
                if occurrence < len(indices):
                    result[indices[occurrence]] = names[side]
            used.update(names.values())
            number += 1
    return result


def _display_parts(name: str) -> tuple[str, str]:
    match = _DISPLAY_SIDE.search(name)
    if not match:
        return name, ""
    return name[:match.start()] + (match[2] or ""), f".{match[1]}"


def _replace_side(token: str, side: str) -> str:
    if token[0].upper() == side:
        return token
    word = side.lower() if len(token) == 1 else {"L": "left", "R": "right"}[side]
    return "".join(
        character.upper() if token[min(index, len(token) - 1)].isupper() else character
        for index, character in enumerate(word)
    )


def authored_bone_name(display_name: str, original_name: str | None, imported_display_name: str) -> str | None:
    """Recover an untouched name verbatim and translate a deliberate Blender rename."""
    if display_name == imported_display_name:
        return original_name

    stem, side = _display_parts(display_name)
    fallback = display_name
    imported_stem, _ = _display_parts(imported_display_name)
    original_stem, original_side = _stem_and_side(original_name)
    ordinal = _NUMBER_SUFFIX.search(imported_stem)
    if ordinal and _fit_name(original_stem, ordinal[0] + original_side) == imported_display_name:
        if stem.endswith(ordinal[0]):
            stem = stem.removesuffix(ordinal[0])
            fallback = stem + side
        imported_stem = imported_stem.removesuffix(ordinal[0])

    parts = _split_side(original_name) if original_name else None
    if not side or parts is None:
        return fallback

    if stem == imported_stem:
        stem = parts.stem
    if not parts.prefix:
        position = 0
    elif not parts.suffix:
        position = len(stem)
    elif _NUMBER_SUFFIX.fullmatch(parts.suffix):
        number = _NUMBER_SUFFIX.search(stem)
        position = number.start() if number else len(stem)
    elif parts.suffix.startswith(("[", " [")) and (bracket := _BRACKETED_SUFFIX.search(stem)):
        position = bracket.start()
    elif stem.startswith(parts.prefix):
        position = len(parts.prefix)
    elif stem.endswith(parts.suffix):
        position = len(stem) - len(parts.suffix)
    else:
        return fallback

    changed_side = side[1].upper()
    token = _replace_side(parts.token, changed_side)
    if parts.alias_end and stem.endswith("[" + parts.alias_end):
        alias = _replace_side(parts.alias_side, changed_side)
        stem = stem[:-len(parts.alias_end)] + alias + parts.alias_end
    return stem[:position] + parts.before_token + token + parts.after_token + stem[position:]
