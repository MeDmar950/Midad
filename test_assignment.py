import unittest
from compiler import compile_source as run
def compile_source(source): return run(source,basic=True)

class Assignment(unittest.TestCase):
    def test_pdf_errors(self):
        for text, expected in [
            ("س 10=", "Syntax Error: Invalid Assignment Statement"),
            ("اطبع ع", "Semantic Error: Variable ع is not declared"),
            ("اقسم س ص", "Lexical Error: Unknown Command")
        ]:
            report=compile_source(text)
            self.assertEqual(": ".join(report["error"][1:3]),expected)
            self.assertFalse(report["output"])

    def test_all_instructions(self):
        r=compile_source("عرف س\nعرف ص\nس = 10\nص = 20\nاجمع س ص\nاطبع س\nاطبع ص\nانتهى")
        self.assertEqual([x[1] for x in r["ir"]],["DECLARE S","DECLARE P","MOV S, 10","MOV P, 20","ADD S, P","PRINT S","PRINT P","HALT"])
        self.assertEqual(r["symbols"],[["س","S",1,"30"],["ص","P",2,"20"]])
        self.assertEqual(r["output"],[[6,"S","30"],[7,"P","20"]])
