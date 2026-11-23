"""Annotate the values used by the HKX and XML writers in the checked-in export."""

import re
from collections import defaultdict
from pathlib import Path


_COMMENT_OR_LITERAL = re.compile(
    r'//[^\n]*|/\*[\s\S]*?\*/|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\''
)
_MODEL_BASE = re.compile(r"^    public (?:partial )?class \w+ : (\w+)", re.M)
_WRITER = re.compile(r"^        public (?:(?:override|virtual|new) )*void (Write|WriteXML)\([^\n]*\)\s*\{", re.M)
_MEMBER = re.compile(
    r"^        (?:public|private|protected|internal) (?:(?:new|readonly) )*"
    r"(?P<type>[\w.]+(?:<[^>\n]+>)?[?\[\]]*) (?P<name>\w+)"
    r"(?:(?P<property> \{ (?:set; get;|get; set;|get;) \})(?=;| =|\s*$)|(?= =|;))",
    re.M,
)
_ANNOTATION = re.compile(r"^        \[(?:field: )?HavokValueMember(?:\(HavokValueProjection\.\w+\))?\]\n", re.M)
_EDGE_ROLE = re.compile(r"HKXBinaryMemberKind\.(Pointer|Inline|Ignored)")
_CALL = re.compile(r"\b(?P<receiver>\w+)\.(?P<method>Write\w*)(?:<[^>\n]+>)?\(")
_NAMEOF = re.compile(r"\bnameof\((?:this\.)?\w+\)")
_IDENTIFIER = re.compile(r"\b\w+\b")
_MODEL_NAME = re.compile(r"(?:m_\w+|unk\d+)\Z")
_MATRIX_TYPE = re.compile(r"\bMatrix4x4\b")
_MATRIX3_METHOD = re.compile(r"Write(?:Matrix3|QSTransform|Rotation)(?:Array|CStyleArray)?\Z")
_MATRIX4_METHOD = re.compile(r"Write(?:Matrix4|Transform)(?:Array|CStyleArray)?\Z")


def _blank(match: re.Match) -> str:
    # Keep offsets and line starts when blanking things the selector should skip.
    return re.sub(r"[^\n]", " ", match[0])


def _matching_close(source: str, start: int, opening: str, closing: str) -> int:
    depth = 1
    for index in range(start + 1, len(source)):
        char = source[index]
        if char == opening:
            depth += 1
        elif char == closing:
            depth -= 1
            if depth == 0:
                return index
    raise ValueError(f"Unclosed {opening}")


def _write_uses(body: str, members: dict[str, re.Match], path: Path) -> dict[str, set[str]]:
    body = _NAMEOF.sub(_blank, body)
    uses = defaultdict(set)
    handled = set()
    for call in _CALL.finditer(body):
        receiver = call['receiver']
        method = call['method']
        if receiver in members:
            uses[receiver].add(method)
            handled.add(call.start('receiver'))
        if receiver not in {'s', 'bw', 'xs'}:
            continue
        end = _matching_close(body, call.end() - 1, '(', ')')
        for argument in _IDENTIFIER.finditer(body, call.end(), end):
            name = argument[0]
            if name not in members:
                if _MODEL_NAME.fullmatch(name):
                    raise ValueError(f"{path}: unrecognized declaration for {name}")
                continue
            uses[name].add(method)
            handled.add(argument.start())

    for token in _IDENTIFIER.finditer(body):
        name = token[0]
        if name not in members or token.start() in handled:
            continue
        # This writer validates the byte before emitting it. The XML writer writes the entire string.
        if path.stem == 'hkPackfileSectionHeader' and name == 'm_nullByte' and name in uses:
            continue
        raise ValueError(f"{path}: audit writer use outside a serialization call: {name}")
    return uses


def annotate_model_members(source: str, *, path: Path) -> str:
    source = _ANNOTATION.sub('', source)
    lexed = _COMMENT_OR_LITERAL.sub(_blank, source)
    members = {member['name']: member for member in _MEMBER.finditer(lexed) if member['name'] != 'Signature'}
    base = _MODEL_BASE.search(lexed)
    writers = list(_WRITER.finditer(lexed))
    if base is None or sorted(writer[1] for writer in writers) != ['Write', 'WriteXML']:
        raise ValueError(f"{path}: expected a Havok model with binary and XML writer methods")
    uses = defaultdict(set)
    for writer in writers:
        end = _matching_close(lexed, writer.end() - 1, '{', '}')
        body = lexed[writer.end():end]
        if base[1] != 'IHavokObject' and f'base.{writer[1]}(' not in body:
            raise ValueError(f"{path}: audit inherited values for {writer[1]} without a base call")
        for name, methods in _write_uses(body, members, path).items():
            uses[name].update(methods)

    insertions = []
    for name, member in members.items():
        methods = uses[name]
        if not methods:
            continue
        previous_line = lexed.rfind('\n', 0, member.start() - 1) + 1
        role = _EDGE_ROLE.search(lexed, previous_line, member.start())
        writes_pointer = any(method.startswith('WriteClassPointer') for method in methods)
        if writes_pointer != (role is not None and role[1] == 'Pointer'):
            raise ValueError(f"{path}: audit pointer annotations for {name}")
        projection = ''
        if _MATRIX_TYPE.search(member['type']):
            if any(not _MATRIX3_METHOD.fullmatch(method) and not _MATRIX4_METHOD.fullmatch(method) for method in methods):
                raise ValueError(f"{path}: audit matrix projection for {name}: {', '.join(sorted(methods))}")
            if all(_MATRIX3_METHOD.fullmatch(method) for method in methods):
                projection = '(HavokValueProjection.Matrix3)'
        target = 'field: ' if member['property'] else ''
        insertions.append((member.start(), f'        [{target}HavokValueMember{projection}]\n'))
    for offset, insertion in reversed(insertions):
        source = source[:offset] + insertion + source[offset:]
    return source
