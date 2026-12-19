"""CS321 | Arabic command compiler. Python 3.9+"""
import re
import sys
from pathlib import Path

COMMANDS = {"عرف": "DECLARE", "اجمع": "ADD", "اطرح": "SUB",
            "اطبع": "PRINT", "انتهى": "HALT"}
GRAMMAR = {"DECLARE": ["ID"], "ADD": ["ID", "ID"], "SUB": ["ID", "ID"],
           "PRINT": ["ID"], "HALT": [], "MOV": ["ID", "EQ", "NUM"]}
PATTERN = re.compile(r"(?P<ID>[^\W\d_]\w*)|(?P<NUM>[+-]?\d+)|(?P<EQ>=)|(?P<BAD>\S)")


class Problem(Exception):
    def __init__(self, kind, message, hint):
        self.details = [kind + " Error", message, hint]
        super().__init__(message)


def scan(line):
    tokens = []
    for match in PATTERN.finditer(line):
        kind, value = match.lastgroup, match.group()
        if kind == "BAD":
            raise Problem("Lexical", "Unknown symbol", f"الرمز {value} غير مسموح به.")
        if value in COMMANDS:
            kind = "KEYWORD"
        tokens.append((kind, value))
    if tokens[0][0] == "ID" and not any(k == "EQ" for k, v in tokens):
        raise Problem("Lexical", "Unknown Command", f"الأمر «{tokens[0][1]}» غير معروف.")
    return tokens


def parse(tokens):
    kinds, values = zip(*tokens)
    op = COMMANDS.get(values[0], "MOV")
    if op != "MOV":
        kinds, values = kinds[1:], values[1:]
    if list(kinds) != GRAMMAR[op]:
        if op == "MOV":
            raise Problem("Syntax", "Invalid Assignment Statement", "اكتب اسم المتغير ثم = ثم عددًا صحيحًا.")
        raise Problem("Syntax", "Invalid command structure",
                      f"عدد المتغيرات المطلوبة بعد الأمر هو {len(GRAMMAR[op])}.")
    if op == "MOV":
        if len(values[2]) > 100:
            raise Problem("Syntax", "Number too long", "استخدم عددًا أقصر من 100 خانة.")
        return op, [values[0], int(values[2])]
    return op, list(values)


def check(op, args, symbols, line):
    if op == "DECLARE":
        name = args[0]
        if name in symbols:
            raise Problem("Semantic", f"Variable {name} already declared", "المتغير معرّف من قبل.")
        label = {"س": "S", "ص": "P"}.get(name, f"V{len(symbols)+1}")
        symbols[name] = {"label": label, "line": line, "assigned": False}
        return
    for name in (args[:1] if op == "MOV" else args):
        if name not in symbols:
            raise Problem("Semantic", f"Variable {name} is not declared", f"أضف «عرف {name}» قبل استخدامه.")
        if op != "MOV" and not symbols[name]["assigned"]:
            raise Problem("Semantic", f"Variable {name} has no value", f"أعطِ المتغير {name} قيمة أولًا.")
    if op == "MOV":
        symbols[args[0]]["assigned"] = True


def generate(op, args, symbols):
    return op, [symbols[x]["label"] if isinstance(x, str) else x for x in args]


def interpret(code):
    memory, output = {}, []
    for line, op, args in code:
        if op == "HALT":
            break
        key = args[0]
        if op == "DECLARE":
            memory[key] = None
        elif op == "MOV":
            memory[key] = args[1]
        elif op == "ADD":
            memory[key] += memory[args[1]]
        elif op == "SUB":
            memory[key] -= memory[args[1]]
        elif op == "PRINT":
            output.append([line, key, str(memory[key])])
    return memory, output


def compile_source(source):
    result = dict(tokens=[], tree=[], ir=[], symbols=[], output=[], error=None)
    symbols, code = {}, []
    line = 1
    memory = {}
    try:
        for line, raw in enumerate(source.splitlines(), 1):
            if not raw.strip():
                continue
            if code and code[-1][1] == "HALT":
                raise Problem("Syntax", "Code after HALT", "ضع «انتهى» في آخر البرنامج.")
            tokens = scan(raw)
            result["tokens"].extend([line, v, k] for k, v in tokens)
            op, args = parse(tokens)
            result["tree"].append([line, op, " • ".join(map(str, args))])
            check(op, args, symbols, line)
            op, operands = generate(op, args, symbols)
            code.append((line, op, operands))
            result["ir"].append([line, (op + " " + ", ".join(map(str, operands))).strip()])
        if not code:
            raise Problem("Syntax", "Empty program", "اكتب أمرًا أو اختر مثالًا.")
        memory, result["output"] = interpret(code)
    except Problem as exc:
        result["error"] = [line] + exc.details
    for name, item in symbols.items():
        value = memory.get(item["label"])
        result["symbols"].append([name, item["label"], item["line"], "—" if value is None else str(value)])
    return result


if __name__ == "__main__":
    if len(sys.argv) > 1:
        source = Path(sys.argv[1]).read_text(encoding="utf-8-sig")
    else:
        if sys.stdin.isatty():
            print("Enter Arabic commands. Finish with انتهى")
        lines = []
        for row in sys.stdin:
            lines.append(row)
            if sys.stdin.isatty() and row.strip() == "انتهى":
                break
        source = "".join(lines)
    data = compile_source(source)
    for section in ("tokens", "tree", "ir", "symbols", "output"):
        print(section.upper())
        for row in data[section]:
            print(row[-1] if section == "output" else "  ".join(map(str, row)))
    if data["error"]:
        n, kind, message, hint = data["error"]
        print(f"Line {n} | {kind}: {message}\n{hint}")
        sys.exit(1)
