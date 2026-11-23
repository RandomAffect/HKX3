#!/usr/bin/env python3

"""Postprocess the checked-in Havok C# exporter output."""

import argparse
from pathlib import Path
import re
import shutil
import sys
import tempfile

from hkx_model_members import annotate_model_members


EXPORT_NAMESPACE = re.compile(r"^(\ufeff?namespace )HKX2\b", re.MULTILINE)
MODEL = re.compile(r"^    public partial class (\w+) : [^\n]+, IEquatable<(\w+)\?>$", re.MULTILINE)
EQUALITY_METHOD = re.compile(r"^        public (?:override )?(?:bool Equals|int GetHashCode)\(", re.MULTILINE)
OBJECT_EQUALS = re.compile(
    r"^        public override bool Equals\(object\? obj\)\n"
    r"        \{\n"
    r"            return Equals\(obj as (\w+)\);\n"
    r"        \}$",
    re.MULTILINE,
)
MODEL_METHOD = re.compile(
    r"^(        public (?:bool Equals\((\w+)\? other\)|override int GetHashCode\(\))\n"
    r"        \{\n)(?: {12}[^\n]*\n|[ \t]*\n)*(        \}$)",
    re.MULTILINE,
)


def regenerate(source: str, path: Path) -> str:
    """Replace the two value methods and add the writer-derived field metadata."""
    model_types = MODEL.findall(source)
    object_types = OBJECT_EQUALS.findall(source)
    method_types = [match[2] for match in MODEL_METHOD.finditer(source)]
    if (
        model_types != [(path.stem, path.stem)]
        or object_types != [path.stem]
        or method_types != [path.stem, None]
        or len(EQUALITY_METHOD.findall(source)) != 3
    ):
        raise ValueError(f"{path.name} does not match the expected model and equality method format")

    def replace_method(match: re.Match[str]) -> str:
        call = "AreEqual(this, other)" if match[2] else "GetHashCode(this)"
        return f"{match[1]}            return HavokValueEquality.{call};\n{match[3]}"

    return annotate_model_members(MODEL_METHOD.sub(replace_method, source), path=path)


def atomic_write(path: Path, content: bytes) -> None:
    """Replace one generated source file after its new contents have been written."""
    with tempfile.NamedTemporaryFile(dir=path.parent, delete=False) as output:
        temporary = Path(output.name)
        try:
            output.write(content)
            output.close()
            shutil.copymode(path, temporary)
            temporary.replace(path)
        finally:
            temporary.unlink(missing_ok=True)


def main() -> int:
    parser = argparse.ArgumentParser(
        description=__doc__,
        epilog="Exit status 1 means --check found stale output. Exit status 2 means the command failed.",
    )
    parser.add_argument("-c", "--check", action="store_true", help="report stale output without rewriting it")
    arguments = sys.argv[1:]
    if arguments[-1:] == ["--"]:
        arguments.pop()
    args = parser.parse_args(arguments)

    project = Path(__file__).resolve().parents[1]
    autogen = project / "HKX3" / "Autogen"
    pending_updates = []
    model_count = 0
    updated_count = 0
    try:
        if not autogen.resolve().is_relative_to(project):
            raise ValueError("Autogen resolves outside the project")
        paths = sorted(autogen.rglob("*.cs"))
        for path in paths:
            if path.is_symlink():
                raise ValueError(f"refusing to process symbolic link {path.name}")
            source = path.read_bytes().decode("utf-8")
            newline = "\r\n" if "\r\n" in source else "\n"
            normalized = source.replace("\r\n", "\n")
            if "\r" in normalized or (newline == "\r\n" and "\n" in source.replace("\r\n", "")):
                raise ValueError(f"{path.name} has unsupported mixed line endings")
            normalized = EXPORT_NAMESPACE.sub(r"\g<1>HKX3", normalized)
            if path.parent == autogen and path.name != "hkxBinaryMember.cs":
                normalized = regenerate(normalized, path)
                model_count += 1
            updated = normalized.replace("\n", newline)
            if updated != source:
                pending_updates.append((path, updated.encode("utf-8")))
        if model_count == 0:
            raise ValueError("no exported model classes found")
        if not args.check:
            for path, content in pending_updates:
                atomic_write(path, content)
                updated_count += 1
    except (OSError, ValueError) as error:
        print(error, file=sys.stderr)
        if updated_count:
            print(f"{updated_count} of {len(pending_updates)} pending files were updated", file=sys.stderr)
        return 2

    if args.check and pending_updates:
        print(f"{len(pending_updates)} of {len(paths)} generated C# files need regeneration", file=sys.stderr)
        return 1
    print(f"{len(paths)} generated C# files checked, {updated_count} updated")
    return 0


if __name__ == "__main__":
    sys.exit(main())
