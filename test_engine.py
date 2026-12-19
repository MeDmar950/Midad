import unittest
from compiler import compile_source as run
import classic
from pathlib import Path

base="عرف س\nعرف ص\nس = 10\nص = 20\n"
example=Path(__file__).with_name('example.txt').read_text('utf-8-sig')
loop="عرف س\nعرف ص\nس=0\nص=2\nكرر 4\nاجمع س ص\nإذا س >= 6\nاطبع س\nنهاية\nنهاية\nانتهى"

class EngineTests(unittest.TestCase):
    def check(self,text,expected):
        r=run(text)
        self.assertIsNone(r["error"],r["error"])
        self.assertTrue(r["verified"])
        self.assertEqual([x[2] for x in r["output"]],list(map(str,expected)))
    def test_modes(self):
        for s in [example,'اقسم س ص','س 10=','اطبع ع',base+'اطرح ص س\nاطبع ص']:
            a,b=classic.compile_source(s),run(s,basic=True)
            for key in ('output','symbols','ir','error'):
                self.assertEqual(a[key],b[key])
    def test_debug(self):
        for step in range(9):
            r=run(example,stop=step)
            self.assertEqual(r['steps'],step)
            self.assertEqual(len(r['output']),max(0,min(2,step-5)))
            self.assertEqual(r['done'],step==8)
        self.assertEqual(run(example,stop=5)['last'],[5,'ADD S, P','S','10','30'])
    def test_ir(self):
        r=run(example)
        self.assertEqual((len(r['ir']),len(r['optimized'])),(8,7))
        self.assertIn([5,'MOV S, 30'],r['optimized'])
    def test_print_barrier(self):
        self.check(base+"اطبع س\nاجمع س ص\nاطبع س",[10,30])
    def test_div(self):
        self.check(base+"س=-7\nص=3\nاقسم س ص\nاطبع س",[-2])
        err=base+'ص=0\nاقسم س ص'
        self.assertEqual(run(err)['error'][:3],[6,'Runtime Error','Division by zero'])
        self.assertIsNone(run(err,stop=5)['error'])
    def test_loop(self):
        self.check(loop,[6,8])
        self.check(loop.replace("كرر 4","كرر 0"),[])
        self.check(base+"كرر 2\nكرر 2\nاضرب س ص\nنهاية\nنهاية\nاطبع س",[1600000])
    def test_skip(self):
        self.check(base+"إذا س > ص\nص=0\nاقسم س ص\nنهاية\nاطبع س",[10])
    def test_errors(self):
        for s in ['نهاية','كرر 3','كرر -1','إذا س = 1','كرر 1\nعرف ع\nنهاية','عرف ع\nكرر 0\nع=2\nنهاية\nاطبع ع']:
            self.assertTrue(run(s)['error'])
        self.assertEqual(run('كرر 1000\nكرر 5\nنهاية\nنهاية')['error'][2],'Step limit reached')
    def test_lint(self):
        r=run(base+'اجمغ س ص',lint=True)
        self.assertEqual(r['fix'],'اجمع س ص')
        self.assertFalse(run(example,lint=True)['output'])
    def test_signed(self):
        for a in range(-5,6):
            for b in range(-5,6):
                for op,value in [('اضرب',a*b),('اطرح',a-b),('اجمع',a+b),('اقسم',int(a/b) if b else None)]:
                    if value is not None:
                        self.check(base+f'س={a}\nص={b}\n{op} س ص\nاطبع س\nاطبع ص',[value,b])
