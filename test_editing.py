import unittest
from compiler import compile_source as run, COMMANDS
from pathlib import Path

class Editing(unittest.TestCase):
    def test_swap(self):
        s=Path('example.txt').read_text('utf-8-sig')
        for op,expected in [('جمع',30),('اجمع',30),('طرح',-10),('اطرح',-10),('ضرب',200),('اضرب',200),('اقسم',0),('قسمة',0)]:
            r=run(s.replace("اجمع",op))
            self.assertEqual(r['output'],[[6,"S",str(expected)],[7,"P","20"]])
            self.assertTrue(r['verified'])
    def test_literals(self):
        self.assertEqual(run("عرف ع\nع=8\nاضرب ع 7\nاقسم ع 4\nاجمع ع 2\nاطرح ع 1\nاطبع ع")["output"][0][2],"15")
        self.assertEqual(run("عرف ن\nن=1\nكرر 4\nضرب ن 2\nنهاية\nاطبع ن")["output"][0][2],"16")
        self.assertEqual(run("عرف ن\nن=1\nقسم ن 0")['error'][1],"Runtime Error")
    def test_new_names(self):
        for name in ['مبيعات','فاتورة','طول','ناتج','price','رصيد_1']:
            s=f"عرف {name}\n{name}=25\n"
            self.assertEqual(run(s+f'اطبع {name}ر',lint=True)['fix'],f'اطبع {name}')
            self.assertEqual(run(s+f'اجمغ {name} 12',lint=True)['fix'],f'اجمع {name} 12')
            self.assertEqual(run(s+f'{name} == 8',lint=True)['fix'],f'{name} = 8')
            self.assertEqual(run(s+f'إذا {name} = 8',lint=True)['fix'],f'إذا {name} == 8')
    def test_ambiguous(self):
        self.assertFalse(run("عرف عدد1\nعرف عدد2\nاطبع عدد3",lint=True)['fix'])
    def test_lint(self):
        for name in ('اجمع','اطرح','اضرب','اقسم','اطبع','كرر','نهاية','انتهى','عرف'):
            args={'عرف':' قيمة','اطبع':' قيمة','كرر':' 2','نهاية':'','انتهى':''}.get(name,' قيمة 5')
            r=run(name+'ر'+args,lint=True)
            self.assertEqual(r['fix'],name+args)
    def test_two_errors(self):
        s='عرف وزن\nوزن = 7\nاضرب وزنن 10\nاطبغ وزن'
        r=run(s,lint=True)
        self.assertEqual(r['fix'],'اضرب وزن 10')
        self.assertEqual(run(s.replace('وزنن','وزن'),lint=True)['fix'],'اطبع وزن')
