import unittest
from pathlib import Path
from compiler import compile_source as run
def compile_source(source): return run(source,basic=True)


class CompilerTests(unittest.TestCase):
    def test_example(self):
        result = compile_source(Path(__file__).with_name("example.txt").read_text(encoding="utf-8-sig"))
        self.assertEqual(result["output"], [[6, "S", "30"], [7, "P", "20"]])
        self.assertEqual(result["ir"][4], [5, "ADD S, P"])
        self.assertEqual(result["symbols"][0], ["س", "S", 1, "30"])

    def test_subtraction(self):
        result = compile_source("عرف س\nعرف ص\nس=١٠\nص=٢٠\nاطرح س ص\nاطبع س")
        self.assertEqual(result["output"][0][-1], "-10")

    def test_errors(self):
        for source, kind, line in [
            ("اقسم س ص", "Lexical", 1), ("س = 2@", "Lexical", 1),
            ("عرف س\nس =", "Syntax", 2), ("اجمع س", "Syntax", 1),
            ("اطبع ع", "Semantic", 1), ("عرف س\nعرف س", "Semantic", 2),
            ("عرف س\nاطبع س", "Semantic", 2), ("انتهى\nعرف س", "Syntax", 2),
            ("عرف س\nس=1\nاطبع س\nاطبع ع", "Semantic", 4),
            ("", "Syntax", 1)]:
            with self.subTest(source=source):
                result = compile_source(source)
                self.assertEqual(result["error"][:2], [line, kind + " Error"])
                self.assertEqual(result["output"], [])


if __name__ == "__main__":
    unittest.main()
