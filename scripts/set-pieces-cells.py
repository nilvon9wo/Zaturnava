"""Set cells of the pieces spreadsheet in place, leaving the rest of the file as it is.

    py -3 scripts/set-pieces-cells.py O15==LeaderPromotionBonus Z5=LeaderPromotionBonus AA5=50 Q15:v=4 \
        name:LeaderPromotionBonus=Sheet1!$AA$5

Each argument is one change to docs/grand/pieces.xlsx, on its first sheet unless a cell says another
(`Settings!B2=1`):

- `sheet+:Settings` adds an empty sheet of that name, after the others, before any other change is made;
- `A1=text` or `A1=12` sets a value, in a new row if its own is not there (its cells styled as those above them);
  `A1==FORMULA` a formula (without its `=`), whose last computed value may follow
  after `@` (`O15==LeaderPromotionBonus@50`);
- `A1:v=12` sets only the last computed value of a formula cell, so that what a reader without a spreadsheet program
  sees stays true;
- `name:Name=Sheet1!$A$1` defines (or redefines) a name;
- `clear:A1` takes the cell away;
- `formulas:OLD=>NEW` replaces the text OLD by NEW in every formula, keeping each one's last computed value (as
  `formulas:$Y$2:$Y$47=>BaseValues`, so that a range of rows becomes a name, and a sort of the rows breaks nothing);
- `row-:14` deletes row 14, moving the rows below it up one, and every reference to them with them (in cells,
  formulas, ranges, comments and names). A range the row was inside shrinks by one;
- `columns:A,B,F,C` keeps the first sheet's columns named, in that order, by their letters before the change (so
  F becomes C here, and the old D and E are dropped); cells, formulas, widths, comments and names move with them, and
  a formula that refers to a dropped column stops it. Done after rows are deleted, before every other change, whose
  cells are named as they are after it;
- `@artifacts/changes.txt` reads changes from that file (relative to the repository), one to a line, so that long
  formulas need no quoting in the shell.

The file is edited as the XML it is, by text, so that nothing it holds is lost; a cell keeps its style, and a new
cell takes the style of the cell to its left. Excel recalculates everything when the file is next opened. Needs
nothing beyond Python itself. Then `py -3 scripts/dump-pieces-sheet.py` shows the result.
"""

import re
import sys
import zipfile
from pathlib import Path
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parent.parent
BOOK = ROOT / "docs" / "grand" / "pieces.xlsx"
SHEET = "xl/worksheets/sheet1.xml"
WORKBOOK = "xl/workbook.xml"


def column_number(reference: str) -> int:
    letters = re.sub(r"\d+$", "", reference)
    number = 0
    for letter in letters:
        number = number * 26 + ord(letter) - ord("A") + 1
    return number


def cell_pattern(reference: str) -> re.Pattern[str]:
    return re.compile(rf'<c r="{reference}"(?P<attributes>[^>]*?)(?:/>|>(?P<body>.*?)</c>)', re.S)


def cell_xml(reference: str, style: str, value: str) -> str:
    style_attribute = f' s="{style}"' if style else ""
    if value.startswith("="):
        formula, _, cached = value[1:].partition("@")
        cached_xml = f"<v>{escape(cached)}</v>" if cached else ""
        return f'<c r="{reference}"{style_attribute}><f>{escape(formula)}</f>{cached_xml}</c>'
    if re.fullmatch(r"-?\d+(\.\d+)?", value):
        return f'<c r="{reference}"{style_attribute}><v>{value}</v></c>'
    return f'<c r="{reference}"{style_attribute} t="inlineStr"><is><t>{escape(value)}</t></is></c>'


def style_of(attributes: str) -> str:
    found = re.search(r'\bs="(\d+)"', attributes)
    return found.group(1) if found else ""


def added_row(sheet: str, row: str) -> str:
    """The sheet with an empty row `row` after the last row above it (or first, if none is), and its dimension grown
    (a row of formatting alone may come far below, as row 1048576 does)."""
    rows = list(re.finditer(r'<row r="(\d+)"[^>]*?(?:/>|>.*?</row>)', sheet, re.S))
    above = [found for found in rows if int(found.group(1)) < int(row)]
    sheet = sheet.replace("<sheetData/>", "<sheetData></sheetData>", 1)
    at = above[-1].end() if above else sheet.index("<sheetData>") + len("<sheetData>")
    sheet = sheet[:at] + f'<row r="{row}"></row>' + sheet[at:]
    return re.sub(
        r'(<dimension ref="[A-Z]+\d+:[A-Z]+)(\d+)(")',
        lambda m: m.group(1) + str(max(int(m.group(2)), int(row))) + m.group(3),
        sheet,
    )


def set_cell(sheet: str, reference: str, value: str) -> str:
    existing = cell_pattern(reference).search(sheet)
    if existing:
        replacement = cell_xml(reference, style_of(existing.group("attributes")), value)
        return sheet[: existing.start()] + replacement + sheet[existing.end() :]
    row = re.sub(r"^[A-Z]+", "", reference)
    found = re.search(rf'<row r="{row}"[^>]*>(?P<cells>.*?)</row>', sheet, re.S)
    if not found:
        sheet = added_row(sheet, row)
        found = re.search(rf'<row r="{row}"[^>]*>(?P<cells>.*?)</row>', sheet, re.S)
    if found is None:
        raise SystemExit(f"row {row} could not be added")
    cells = list(re.finditer(r'<c r="(?P<ref>[A-Z]+\d+)"(?P<attributes>[^>]*?)(?:/>|>.*?</c>)', found.group("cells"), re.S))
    before = [cell for cell in cells if column_number(cell.group("ref")) < column_number(reference)]
    # a new cell takes the style of the cell to its left; in a new row, of the cell above it
    above = cell_pattern(re.sub(r"\d+$", str(int(row) - 1), reference)).search(sheet)
    style = style_of(before[-1].group("attributes")) if before else style_of(above.group("attributes")) if above else ""
    at = found.start("cells") + (before[-1].end() if before else 0)
    return sheet[:at] + cell_xml(reference, style, value) + sheet[at:]


def set_cached(sheet: str, reference: str, cached: str) -> str:
    existing = cell_pattern(reference).search(sheet)
    if not existing or "<f" not in (existing.group("body") or ""):
        raise SystemExit(f"{reference} holds no formula")
    body = re.sub(r"<v>.*?</v>", "", existing.group("body"), flags=re.S) + f"<v>{escape(cached)}</v>"
    attributes = re.sub(r'\st="[^"]*"', "", existing.group("attributes"))
    replacement = f'<c r="{reference}"{attributes}>{body}</c>'
    return sheet[: existing.start()] + replacement + sheet[existing.end() :]


def cleared(sheet: str, reference: str) -> str:
    """The sheet without the cell, if it holds one."""
    existing = cell_pattern(reference).search(sheet)
    return sheet[: existing.start()] + sheet[existing.end() :] if existing else sheet


def formulas_replaced(sheet: str, old: str, new: str) -> str:
    """Every formula with `old` replaced by `new`, its last computed value kept."""
    return re.sub(
        r"(<f[^>]*>)(.*?)(</f>)",
        lambda m: m.group(1) + m.group(2).replace(escape(old), escape(new)) + m.group(3),
        sheet,
        flags=re.S,
    )


def set_name(workbook: str, name: str, reference: str) -> str:
    defined = f'<definedName name="{name}">{escape(reference)}</definedName>'
    existing = re.search(rf'<definedName name="{re.escape(name)}"[^>]*>.*?</definedName>', workbook, re.S)
    if existing:
        return workbook[: existing.start()] + defined + workbook[existing.end() :]
    if "<definedNames>" in workbook:
        return workbook.replace("</definedNames>", defined + "</definedNames>", 1)
    return workbook.replace("</sheets>", "</sheets><definedNames>" + defined + "</definedNames>", 1)


REFERENCE = re.compile(r"(?<![A-Za-z_\d])(\$?[A-Z]{1,3}\$?)(\d+)(?![\d(])")


def shift_references(text: str, deleted: int) -> str:
    """Every cell reference below the deleted row, one row up."""

    def shifted(found: re.Match[str]) -> str:
        row = int(found.group(2))
        return found.group(1) + str(row - 1 if row > deleted else row)

    return REFERENCE.sub(shifted, text)


def delete_row(parts: dict[str, bytes], deleted: int) -> None:
    sheet = parts[SHEET].decode("utf-8")
    row = re.search(rf'<row r="{deleted}"[^>]*?(?:/>|>.*?</row>)', sheet, re.S)
    if not row:
        raise SystemExit(f"row {deleted} is not in the sheet")
    if re.search(r'<f t="shared"[^>]*ref=', row.group(0)):
        raise SystemExit(f"row {deleted} holds the master of a shared formula")
    sheet = sheet[: row.start()] + sheet[row.end() :]
    # Text the sheet shows (inline or shared strings) is never a reference: only markup and formulas are shifted.
    sheet = re.sub(
        r'(?<=\s)(r|ref|sqref)="([^"]*)"',
        lambda m: f'{m.group(1)}="{shift_references(m.group(2), deleted)}"',
        sheet,
    )
    sheet = re.sub(
        r"(<f[^>]*>)(.*?)(</f>)",
        lambda m: m.group(1) + shift_references(m.group(2), deleted) + m.group(3),
        sheet,
        flags=re.S,
    )
    parts[SHEET] = sheet.encode("utf-8")
    for name in [name for name in parts if re.fullmatch(r"xl/comments\d*\.xml", name)]:
        comments = parts[name].decode("utf-8")
        comments = re.sub(rf'<comment ref="[A-Z]+{deleted}".*?</comment>', "", comments, flags=re.S)
        comments = re.sub(r'ref="([^"]*)"', lambda m: f'ref="{shift_references(m.group(1), deleted)}"', comments)
        parts[name] = comments.encode("utf-8")
    workbook = parts[WORKBOOK].decode("utf-8")
    workbook = re.sub(
        r"(<definedName[^>]*>)(.*?)(</definedName>)",
        lambda m: m.group(1) + shift_references(m.group(2), deleted) + m.group(3),
        workbook,
        flags=re.S,
    )
    parts[WORKBOOK] = workbook.encode("utf-8")


def first_group(pattern: str, text: str) -> str:
    """The first group of the pattern's first match in `text`; none is an error."""
    found = re.search(pattern, text)
    if not found:
        raise SystemExit(f"{pattern} is not in {text[:80]}")
    return found.group(1)


def letters_of(number: int) -> str:
    text = ""
    while number:
        number, rest = divmod(number - 1, 26)
        text = chr(ord("A") + rest) + text
    return text


COLUMN_RANGE = re.compile(r"(?<![A-Za-z_\d$])(\$?)([A-Z]{1,3}):(\$?)([A-Z]{1,3})(?![A-Za-z_\d(])")


def columns_moved(text: str, moved: dict[int, int]) -> str:
    """Every cell and whole-column reference in `text` in its column's new place; one to a dropped column is an
    error, as a formula would be broken by it."""

    def new_letters(old: str, found: str) -> str:
        number = column_number(old)
        if number not in moved:
            raise SystemExit(f"{found} refers to a dropped column")
        return letters_of(moved[number])

    def cell(found: re.Match[str]) -> str:
        column = found.group(1)
        lead = "$" if column.startswith("$") else ""
        trail = "$" if column.endswith("$") and len(column) > 1 else ""
        return lead + new_letters(column.strip("$"), found.group(0)) + trail + found.group(2)

    def whole(found: re.Match[str]) -> str:
        return (
            found.group(1)
            + new_letters(found.group(2), found.group(0))
            + ":"
            + found.group(3)
            + new_letters(found.group(4), found.group(0))
        )

    return REFERENCE.sub(cell, COLUMN_RANGE.sub(whole, text))


def part_of_relationship(parts: dict[str, bytes], rels: str, kind: str) -> str | None:
    """The part the first sheet's relationship of `kind` (comments, vmlDrawing) points at, if it has one."""
    if rels not in parts:
        return None
    found = re.search(rf'Target="(?P<target>[^"]*{kind}[^"]*)"', parts[rels].decode("utf-8"))
    if not found:
        return None
    target = found.group("target")
    return target.lstrip("/") if target.startswith("/") else "xl/" + target.replace("../", "")


def reorder_columns(parts: dict[str, bytes], order: list[str]) -> None:
    """The first sheet's columns as `order` names them, by their letters now: the first becomes A, and so on; a
    column not named is dropped. Cells, formulas, column widths, comments and names move with them."""
    moved = {column_number(old): new for new, old in enumerate(order, start=1)}
    if len(moved) != len(order):
        raise SystemExit("a column is named twice")
    sheet = parts[SHEET].decode("utf-8")
    for unsupported in ('<f t="shared"', "<mergeCell ", "<tablePart ", "<dataValidation", "<hyperlink "):
        if unsupported in sheet:
            shown = re.findall(rf"{unsupported}.*?>.*?</", sheet, re.S)[:3]
            raise SystemExit(f"the sheet holds {unsupported.strip('<')}, which moving columns does not handle: {shown}")

    def row_moved(found: re.Match[str]) -> str:
        if found.group(2) is None:
            return re.sub(r'\sspans="[^"]*"', "", found.group(0))
        cells =re.finditer(r'<c r="(?P<column>[A-Z]+)(?P<row>\d+)"(?P<rest>[^>]*?(?:/>|>.*?</c>))', found.group(2), re.S)
        kept = sorted(
            (moved[column_number(cell.group("column"))], cell.group("row"), cell.group("rest"))
            for cell in cells
            if column_number(cell.group("column")) in moved
        )
        tag = re.sub(r'\sspans="[^"]*"', "", found.group(1))
        return tag + "".join(f'<c r="{letters_of(column)}{row}"{rest}' for column, row, rest in kept) + found.group(3)

    # A row of formatting alone closes itself (<row .../>), holding no cells.
    sheet = re.sub(r"<row\b[^>]*/>|(<row\b[^>]*>)(.*?)(</row>)", row_moved, sheet, flags=re.S)

    def formula_moved(found: re.Match[str]) -> str:
        if "!" in found.group(2):
            raise SystemExit(f"a formula refers to another sheet: {found.group(2)}")
        return found.group(1) + columns_moved(found.group(2), moved) + found.group(3)

    sheet = re.sub(r"(<f[^>]*>)(.*?)(</f>)", formula_moved, sheet, flags=re.S)

    widths: list[tuple[int, str]] = []
    for col in re.finditer(r"<col\b([^>]*)/>", sheet):
        low = int(first_group(r'\bmin="(\d+)"', col.group(1)))
        high = int(first_group(r'\bmax="(\d+)"', col.group(1)))
        rest = re.sub(r'\s(min|max)="\d+"', "", col.group(1))
        widths.extend((moved[number], rest) for number in range(low, min(high, 16384) + 1) if number in moved)
    if widths:
        rebuilt = "".join(f'<col min="{number}" max="{number}"{rest}/>' for number, rest in sorted(widths))
        sheet = re.sub(r"<cols>.*?</cols>", f"<cols>{rebuilt}</cols>", sheet, flags=re.S)

    last = letters_of(len(order))
    sheet = re.sub(r'(<dimension ref="A1:)[A-Z]+(\d+")', rf"\g<1>{last}\g<2>", sheet)
    sheet = re.sub(r'(<autoFilter ref="A1:)[A-Z]+(\d+")', rf"\g<1>{last}\g<2>", sheet)

    def view_moved(found: re.Match[str]) -> str:
        cell = re.fullmatch(r"([A-Z]+)(\d+)", found.group(2))
        if not cell or column_number(cell.group(1)) not in moved:
            return f'{found.group(1)}="A1"'
        return f'{found.group(1)}="{letters_of(moved[column_number(cell.group(1))])}{cell.group(2)}"'

    sheet = re.sub(
        r"<sheetViews>.*?</sheetViews>",
        lambda views: re.sub(r'\b(activeCell|sqref|topLeftCell)="([^"]*)"', view_moved, views.group(0)),
        sheet,
        flags=re.S,
    )

    def formatting_moved(found: re.Match[str]) -> str:
        """A conditional format on the ranges it had still kept, moved; none, if none is."""
        kept = [
            columns_moved(each, moved)
            for each in found.group(1).split()
            if all(column_number(end.strip("$")) in moved for end in re.findall(r"\$?[A-Z]+", each))
        ]
        if not kept:
            return ""
        body = re.sub(
            r"(<formula>)(.*?)(</formula>)",
            lambda m: m.group(1) + columns_moved(m.group(2), moved) + m.group(3),
            found.group(2),
            flags=re.S,
        )
        return f'<conditionalFormatting sqref="{" ".join(kept)}"{body}</conditionalFormatting>'

    sheet = re.sub(
        r'<conditionalFormatting sqref="([^"]*)"(.*?)</conditionalFormatting>', formatting_moved, sheet, flags=re.S
    )
    parts[SHEET] = sheet.encode("utf-8")

    rels = "xl/worksheets/_rels/sheet1.xml.rels"
    comments_part = part_of_relationship(parts, rels, "comments")
    if comments_part:
        comments = parts[comments_part].decode("utf-8")

        def comment_moved(found: re.Match[str]) -> str:
            if column_number(found.group(1)) not in moved:
                return ""
            return found.group(0).replace(f'ref="{found.group(1)}"', f'ref="{columns_moved(found.group(1), moved)}"', 1)

        comments = re.sub(r'<comment ref="([A-Z]+\d+)".*?</comment>', comment_moved, comments, flags=re.S)
        parts[comments_part] = comments.encode("utf-8")
    drawing_part = part_of_relationship(parts, rels, "vmlDrawing")
    if drawing_part:
        drawing = parts[drawing_part].decode("utf-8")

        def shape_moved(found: re.Match[str]) -> str:
            column = re.search(r"<x:Column>(\d+)</x:Column>", found.group(0))
            if not column:
                return found.group(0)
            number = int(column.group(1)) + 1
            if number not in moved:
                return ""
            return found.group(0).replace(column.group(0), f"<x:Column>{moved[number] - 1}</x:Column>", 1)

        drawing = re.sub(r"<v:shape\b.*?</v:shape>", shape_moved, drawing, flags=re.S)
        parts[drawing_part] = drawing.encode("utf-8")

    # The calculation chain names cells by place; Excel rebuilds it when it is missing.
    if "xl/calcChain.xml" in parts:
        del parts["xl/calcChain.xml"]
        types = parts[CONTENT_TYPES].decode("utf-8")
        parts[CONTENT_TYPES] = re.sub(r'<Override PartName="/xl/calcChain.xml"[^>]*/>', "", types).encode("utf-8")
        workbook_rels = parts[RELATIONSHIPS].decode("utf-8")
        parts[RELATIONSHIPS] = re.sub(r'<Relationship\b[^>]*Target="[^"]*calcChain.xml"[^>]*/>', "", workbook_rels).encode(
            "utf-8"
        )

    workbook = parts[WORKBOOK].decode("utf-8")
    first = first_group(r'<sheet\b[^>]*\bname="([^"]+)"', workbook)
    on_first = re.compile(rf"('?{re.escape(first)}'?!)([$A-Z\d:]+)")
    workbook = re.sub(
        r"(<definedName[^>]*>)(.*?)(</definedName>)",
        lambda m: m.group(1) + on_first.sub(lambda r: r.group(1) + columns_moved(r.group(2), moved), m.group(2))
        + m.group(3),
        workbook,
        flags=re.S,
    )
    parts[WORKBOOK] = workbook.encode("utf-8")
    for name, part in sheet_parts(parts).items():
        if part != SHEET and re.search(rf"<f[^>]*>[^<]*{re.escape(first)}!", parts[part].decode("utf-8")):
            raise SystemExit(f"a formula on {name} refers to {first}, which moving columns does not handle")


RELATIONSHIPS = "xl/_rels/workbook.xml.rels"
CONTENT_TYPES = "[Content_Types].xml"
WORKSHEET_TYPE = "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"
WORKSHEET_RELATIONSHIP = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"
EMPTY_SHEET = (
    '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n'
    '<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" '
    'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheetData></sheetData></worksheet>'
)


def sheet_parts(parts: dict[str, bytes]) -> dict[str, str]:
    """Each sheet's part in the file, by the sheet's name."""
    workbook = parts[WORKBOOK].decode("utf-8")
    rels = parts[RELATIONSHIPS].decode("utf-8")
    targets = {
        found.group("id"): found.group("target")
        for found in re.finditer(r'<Relationship\b(?=[^>]*\bId="(?P<id>[^"]+)")(?=[^>]*\bTarget="(?P<target>[^"]+)")', rels)
    }
    found = {}
    for sheet in re.finditer(r'<sheet\b(?=[^>]*\bname="(?P<name>[^"]+)")(?=[^>]*:id="(?P<id>[^"]+)")', workbook):
        target = targets[sheet.group("id")].lstrip("/")
        found[sheet.group("name")] = target if target.startswith("xl/") else "xl/" + target
    return found


def add_sheet(parts: dict[str, bytes], name: str) -> None:
    """A new, empty sheet called `name`, after the others."""
    if name in sheet_parts(parts):
        raise SystemExit(f"there is a sheet {name} already")
    number = 1
    while f"xl/worksheets/sheet{number}.xml" in parts:
        number += 1
    part = f"xl/worksheets/sheet{number}.xml"
    parts[part] = EMPTY_SHEET.encode("utf-8")
    types = parts[CONTENT_TYPES].decode("utf-8")
    override = f'<Override PartName="/{part}" ContentType="{WORKSHEET_TYPE}"/>'
    parts[CONTENT_TYPES] = types.replace("</Types>", override + "</Types>", 1).encode("utf-8")
    rels = parts[RELATIONSHIPS].decode("utf-8")
    used = [int(found) for found in re.findall(r'\bId="rId(\d+)"', rels)]
    relationship = f"rId{max(used, default=0) + 1}"
    added = f'<Relationship Id="{relationship}" Type="{WORKSHEET_RELATIONSHIP}" Target="worksheets/sheet{number}.xml"/>'
    parts[RELATIONSHIPS] = rels.replace("</Relationships>", added + "</Relationships>", 1).encode("utf-8")
    workbook = parts[WORKBOOK].decode("utf-8")
    ids = [int(found) for found in re.findall(r'<sheet\b[^>]*\bsheetId="(\d+)"', workbook)]
    prefix = re.search(r'<sheet\b[^>]*\b(\w+):id="', workbook)
    attribute = f"{prefix.group(1) if prefix else 'r'}:id"
    entry = f'<sheet name="{escape(name)}" sheetId="{max(ids, default=0) + 1}" {attribute}="{relationship}"/>'
    parts[WORKBOOK] = workbook.replace("</sheets>", entry + "</sheets>", 1).encode("utf-8")


def recalculate_on_load(workbook: str) -> str:
    if "<calcPr" not in workbook:
        return workbook.replace("</workbook>", '<calcPr fullCalcOnLoad="1"/></workbook>', 1)
    if "fullCalcOnLoad" in workbook:
        return re.sub(r'fullCalcOnLoad="[^"]*"', 'fullCalcOnLoad="1"', workbook)
    return workbook.replace("<calcPr", '<calcPr fullCalcOnLoad="1"', 1)


def expanded(arguments: list[str]) -> list[str]:
    """Each `@path` argument replaced by the changes in that file, one to a line (blank lines skipped)."""
    changes: list[str] = []
    for argument in arguments:
        if argument.startswith("@"):
            lines = (ROOT / argument[1:]).read_text(encoding="utf-8").splitlines()
            changes.extend(line for line in lines if line.strip())
        else:
            changes.append(argument)
    return changes


def main(changes: list[str]) -> None:
    changes = expanded(changes)
    with zipfile.ZipFile(BOOK) as book:
        parts = {item.filename: book.read(item.filename) for item in book.infolist()}
        infos = book.infolist()
    for change in [change for change in changes if change.startswith("row-:")]:
        delete_row(parts, int(change[len("row-:") :]))
    changes = [change for change in changes if not change.startswith("row-:")]
    for change in [change for change in changes if change.startswith("columns:")]:
        reorder_columns(parts, change[len("columns:") :].split(","))
    changes = [change for change in changes if not change.startswith("columns:")]
    for change in [change for change in changes if change.startswith("sheet+:")]:
        add_sheet(parts, change[len("sheet+:") :])
    changes = [change for change in changes if not change.startswith("sheet+:")]
    named = sheet_parts(parts)
    texts: dict[str, str] = {}

    def on_sheet(reference: str) -> tuple[str, str]:
        """The part a cell reference's sheet is (the first sheet's, unless it says `Name!A1`), and the cell."""
        sheet_name, _, cell = reference.rpartition("!")
        if sheet_name and sheet_name not in named:
            raise SystemExit(f"there is no sheet {sheet_name}")
        part = named[sheet_name] if sheet_name else SHEET
        texts.setdefault(part, parts[part].decode("utf-8"))
        return part, cell

    workbook = parts[WORKBOOK].decode("utf-8")
    for change in changes:
        target, _, value = change.partition("=")
        if target.startswith("name:"):
            workbook = set_name(workbook, target[len("name:") :], value)
        elif target.startswith("clear:"):
            part, cell = on_sheet(target[len("clear:") :])
            texts[part] = cleared(texts[part], cell)
        elif change.startswith("formulas:"):
            old, _, new = change[len("formulas:") :].partition("=>")
            part, _ = on_sheet("A1")
            texts[part] = formulas_replaced(texts[part], old, new)
        elif target.endswith(":v"):
            part, cell = on_sheet(target[: -len(":v")])
            texts[part] = set_cached(texts[part], cell, value)
        else:
            part, cell = on_sheet(target)
            texts[part] = set_cell(texts[part], cell, value)
    for part, text in texts.items():
        parts[part] = text.encode("utf-8")
    parts[WORKBOOK] = recalculate_on_load(workbook).encode("utf-8")
    known = {info.filename for info in infos}
    with zipfile.ZipFile(BOOK, "w", zipfile.ZIP_DEFLATED) as book:
        for info in infos:
            book.writestr(info, parts[info.filename])
        for name in [name for name in parts if name not in known]:
            book.writestr(name, parts[name])
    print(f"set {len(changes)} change(s) in {BOOK.relative_to(ROOT)}")


if __name__ == "__main__":
    main(sys.argv[1:])
