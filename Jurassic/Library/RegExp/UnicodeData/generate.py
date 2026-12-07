#!/usr/bin/env python3
"""Generates UnicodeData.bin, the Unicode property data used by RegExp property escapes
(\\p{...} and \\P{...}), from the Unicode Character Database.

Usage: python3 generate.py <ucd-directory>

The directory must contain these files of the Unicode version that the engine targets (from
https://www.unicode.org/Public/<version>/ucd/, including the extracted/ and emoji/
subdirectories): DerivedGeneralCategory.txt, Scripts.txt, ScriptExtensions.txt, PropList.txt,
DerivedCoreProperties.txt, DerivedBinaryProperties.txt, DerivedNormalizationProps.txt,
emoji-data.txt, PropertyAliases.txt and PropertyValueAliases.txt; and, from
https://www.unicode.org/Public/<version>/emoji/, emoji-sequences.txt and
emoji-zwj-sequences.txt.

File format (zlib-compressed): the magic "JSUD", a format version byte, the Unicode version,
then a count of records.  Each record is a kind byte, a name and a list of code point ranges,
or (for aliases) a kind byte, an alias and the name it stands for, or (for properties of
strings) a kind byte, a name and a list of strings, each a count of code points followed by
the code points.  Strings are
length-prefixed UTF-8 (as written by .NET's BinaryWriter); integers are 7-bit encoded.  Ranges
are a count, followed by each range as (start - previous end, end - start).
"""

import os
import re
import sys
import zlib

MAX_CODE_POINT = 0x10FFFF

# Record kinds.
KIND_GENERAL_CATEGORY = 0   # A leaf general category, by short name (e.g. "Lu").
KIND_SCRIPT = 1             # A script, by long name (e.g. "Latin").
KIND_SCRIPT_EXTENSIONS = 2  # Script_Extensions of a script, only if it differs from Script.
KIND_BINARY = 3             # A binary property, by long name (e.g. "Alphabetic").
KIND_SCRIPT_ALIAS = 4       # A script alias (e.g. "Latn" for "Latin").
KIND_BINARY_ALIAS = 5       # A binary property alias (e.g. "Alpha" for "Alphabetic").
KIND_STRING_PROPERTY = 6    # A property of strings (e.g. "Basic_Emoji"), as code point sequences.

FORMAT_VERSION = 2

# The binary properties of ECMA-262 (table-binary-unicode-properties), apart from Any, ASCII
# and Assigned, which are computed.
BINARY_PROPERTIES = [
    "ASCII_Hex_Digit", "Alphabetic", "Bidi_Control", "Bidi_Mirrored", "Case_Ignorable", "Cased",
    "Changes_When_Casefolded", "Changes_When_Casemapped", "Changes_When_Lowercased",
    "Changes_When_NFKC_Casefolded", "Changes_When_Titlecased", "Changes_When_Uppercased", "Dash",
    "Default_Ignorable_Code_Point", "Deprecated", "Diacritic", "Emoji", "Emoji_Component",
    "Emoji_Modifier", "Emoji_Modifier_Base", "Emoji_Presentation", "Extended_Pictographic",
    "Extender", "Grapheme_Base", "Grapheme_Extend", "Hex_Digit", "IDS_Binary_Operator",
    "IDS_Trinary_Operator", "ID_Continue", "ID_Start", "Ideographic", "Join_Control",
    "Logical_Order_Exception", "Lowercase", "Math", "Noncharacter_Code_Point", "Pattern_Syntax",
    "Pattern_White_Space", "Quotation_Mark", "Radical", "Regional_Indicator", "Sentence_Terminal",
    "Soft_Dotted", "Terminal_Punctuation", "Unified_Ideograph", "Uppercase", "Variation_Selector",
    "White_Space", "XID_Continue", "XID_Start",
]

# The properties of strings of ECMA-262 (table-binary-unicode-properties-of-strings), apart from
# RGI_Emoji, which is the union of the others.
STRING_PROPERTIES = [
    "Basic_Emoji", "Emoji_Keycap_Sequence", "RGI_Emoji_Modifier_Sequence",
    "RGI_Emoji_Flag_Sequence", "RGI_Emoji_Tag_Sequence", "RGI_Emoji_ZWJ_Sequence",
]

STRING_PROPERTY_FILES = ["emoji-sequences.txt", "emoji-zwj-sequences.txt"]

BINARY_PROPERTY_FILES = [
    "PropList.txt", "DerivedCoreProperties.txt", "DerivedBinaryProperties.txt",
    "DerivedNormalizationProps.txt", "emoji-data.txt",
]


def read_lines(directory, file_name):
    with open(os.path.join(directory, file_name), encoding="utf-8") as f:
        for line in f:
            line = line.split("#", 1)[0].strip()
            if line:
                yield [field.strip() for field in line.split(";")]


def parse_code_points(text):
    if ".." in text:
        start, end = text.split("..")
        return int(start, 16), int(end, 16)
    return int(text, 16), int(text, 16)


def read_property_file(directory, file_name):
    """Returns a dictionary of value -> list of (start, end), for files of the form
    'code points ; value'.  Lines with more fields (e.g. 'code points ; NFKC_CF ; mapping') are
    keyed by the second field."""
    result = {}
    for fields in read_lines(directory, file_name):
        result.setdefault(fields[1], []).append(parse_code_points(fields[0]))
    return result


def normalize(ranges):
    ranges = sorted(ranges)
    result = []
    for start, end in ranges:
        if result and start <= result[-1][1] + 1:
            result[-1] = (result[-1][0], max(result[-1][1], end))
        else:
            result.append((start, end))
    return result


def write_int(out, value):
    while value >= 0x80:
        out.append((value & 0x7F) | 0x80)
        value >>= 7
    out.append(value)


def write_string(out, text):
    data = text.encode("utf-8")
    write_int(out, len(data))
    out.extend(data)


def write_ranges(out, ranges):
    write_int(out, len(ranges))
    previous_end = -1
    for start, end in ranges:
        write_int(out, start - previous_end - 1)
        write_int(out, end - start)
        previous_end = end


def main():
    if len(sys.argv) != 2:
        print(__doc__)
        sys.exit(1)
    directory = sys.argv[1]
    with open(os.path.join(directory, "Scripts.txt"), encoding="utf-8") as f:
        version = re.match(r"# Scripts-(\d+\.\d+\.\d+)\.txt", f.readline()).group(1)

    records = []

    # General categories (unlisted code points are Cn).
    categories = read_property_file(directory, "DerivedGeneralCategory.txt")
    for name in sorted(categories):
        records.append((KIND_GENERAL_CATEGORY, name, normalize(categories[name])))

    # Script and Script_Extensions (code points not listed in ScriptExtensions.txt have the
    # extensions {Script}).
    short_to_long = {}
    script_aliases = []
    for fields in read_lines(directory, "PropertyValueAliases.txt"):
        if fields[0] == "sc":
            short_to_long[fields[1]] = fields[2]
            for alias in [fields[1]] + fields[3:]:
                if alias != fields[2]:
                    script_aliases.append((alias, fields[2]))
    scripts = {name: normalize(ranges) for name, ranges in read_property_file(directory, "Scripts.txt").items()}
    unknown = []
    previous_end = -1
    for start, end in normalize(r for ranges in scripts.values() for r in ranges):
        if start > previous_end + 1:
            unknown.append((previous_end + 1, start - 1))
        previous_end = end
    if previous_end < MAX_CODE_POINT:
        unknown.append((previous_end + 1, MAX_CODE_POINT))
    scripts["Unknown"] = unknown
    script_of = {}
    for name, ranges in scripts.items():
        for start, end in ranges:
            for cp in range(start, end + 1):
                script_of[cp] = name
    extensions = {}
    for fields in read_lines(directory, "ScriptExtensions.txt"):
        start, end = parse_code_points(fields[0])
        for cp in range(start, end + 1):
            extensions[cp] = [short_to_long[s] for s in fields[1].split()]
    for name in sorted(short_to_long.values()):
        script_ranges = scripts.get(name, [])
        records.append((KIND_SCRIPT, name, script_ranges))
        code_points = set()
        for start, end in script_ranges:
            code_points.update(cp for cp in range(start, end + 1) if cp not in extensions)
        code_points.update(cp for cp, names in extensions.items() if name in names)
        extension_ranges = normalize((cp, cp) for cp in code_points)
        if extension_ranges != script_ranges:
            records.append((KIND_SCRIPT_EXTENSIONS, name, extension_ranges))
    for alias, name in sorted(script_aliases):
        records.append((KIND_SCRIPT_ALIAS, alias, name))

    # Binary properties.
    binary = {}
    for file_name in BINARY_PROPERTY_FILES:
        for name, ranges in read_property_file(directory, file_name).items():
            if name in BINARY_PROPERTIES:
                binary.setdefault(name, []).extend(ranges)
    for name in BINARY_PROPERTIES:
        if name not in binary:
            raise Exception("Missing binary property " + name)
        records.append((KIND_BINARY, name, normalize(binary[name])))
    for fields in read_lines(directory, "PropertyAliases.txt"):
        if fields[1] in BINARY_PROPERTIES:
            for alias in [fields[0]] + fields[2:]:
                if alias != fields[1]:
                    records.append((KIND_BINARY_ALIAS, alias, fields[1]))

    # Properties of strings: a range stands for each of its code points.
    strings = {name: [] for name in STRING_PROPERTIES}
    for file_name in STRING_PROPERTY_FILES:
        for fields in read_lines(directory, file_name):
            if fields[1] not in strings:
                continue
            if ".." in fields[0]:
                start, end = parse_code_points(fields[0])
                strings[fields[1]].extend([cp] for cp in range(start, end + 1))
            else:
                strings[fields[1]].append([int(cp, 16) for cp in fields[0].split()])
    for name in STRING_PROPERTIES:
        if not strings[name]:
            raise Exception("Missing property of strings " + name)
        records.append((KIND_STRING_PROPERTY, name, sorted(strings[name])))

    out = bytearray(b"JSUD")
    out.append(FORMAT_VERSION)
    write_string(out, version)
    write_int(out, len(records))
    for kind, name, value in records:
        out.append(kind)
        write_string(out, name)
        if isinstance(value, str):
            write_string(out, value)
        elif kind == KIND_STRING_PROPERTY:
            write_int(out, len(value))
            for sequence in value:
                write_int(out, len(sequence))
                for cp in sequence:
                    write_int(out, cp)
        else:
            write_ranges(out, value)
    output_path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "UnicodeData.bin")
    with open(output_path, "wb") as f:
        f.write(zlib.compress(bytes(out), 9))
    print(f"Unicode {version}: {len(records)} records, {len(out)} bytes, {os.path.getsize(output_path)} bytes compressed")


if __name__ == "__main__":
    main()
