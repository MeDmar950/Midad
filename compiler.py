"""Midad: extended front end, optimizer and bounded IR interpreter."""
import re
import sys
import operator
from pathlib import Path
import classic
from classic import Problem, check

COMMANDS = {**classic.COMMANDS,"اضرب":"MUL","اقسم":"DIV","إذا":"IF",
            "اذا":"IF","كرر":"REPEAT","نهاية":"END"}
ALIASES={"جمع":"ADD","طرح":"SUB","ضرب":"MUL","قسم":"DIV","قسمة":"DIV","قسمه":"DIV",
         "الضرب":"MUL","القسمة":"DIV","الجمع":"ADD","الطرح":"SUB","إضرب":"MUL","إقسم":"DIV",
         "أضرب":"MUL","أقسم":"DIV","إجمع":"ADD","أجمع":"ADD","إطرح":"SUB","إنتهى":"HALT",
         "انتهي":"HALT","إطبع":"PRINT","أطبع":"PRINT","نهايه":"END"}
GRAMMAR = dict(classic.GRAMMAR, MUL=["ID","ID"], DIV=["ID","ID"],
               REPEAT=["NUM"], END=[])
CMP = {"==":operator.eq, "!=":operator.ne, ">":operator.gt,
       "<":operator.lt, ">=":operator.ge, "<=":operator.le}
MATH = ("ADD","SUB","MUL","DIV")
FLOW = ("REPEAT","IF","END")
PATTERN = re.compile(r"(?P<CMP>==|!=|>=|<=|>|<)|"+classic.PATTERN.pattern)
LIMIT = 3000

def distance(a,b):
    """Levenshtein with a single previous row."""
    row = list(range(len(b)+1))
    for i,x in enumerate(a,1):
        new = [i]
        for j,y in enumerate(b,1):
            new.append(min(new[-1]+1,row[j]+1,row[j-1]+(x!=y)))
        row = new
    return row[-1]

def suggest(word, choices, max_errors=1):
    if not word or len(word)>64:
        return ""
    ranked=[]
    for candidate in choices:
        if abs(len(word)-len(candidate))>max_errors: continue
        score=distance(word,candidate)
        if score==2 and len(word)==len(candidate):
            # Adjacent transposition counts as one typo.
            i=next((i for i,c in enumerate(word) if c!=candidate[i]),len(word))
            if i+1<len(word) and word[:i]+word[i:i+2][::-1]+word[i+2:]==candidate:
                score=1
        if score<=max_errors:ranked.append((score,candidate))
    ranked.sort()
    if not ranked or ranked[0][0]==0 or len(ranked)>1 and ranked[1][0]==ranked[0][0]:
        return ""
    return ranked[0][1]

def correction(raw, symbols, error, basic):
    """Fix only the failing line, using the active grammar and declared names."""
    if basic or not raw.strip() or error[0]=="Runtime Error":return ""
    parts=list(PATTERN.finditer(raw))
    first=parts[0]
    word=first.group()
    def replace(m,new):
        return raw[:m.start()]+new+raw[m.end():]
    if error[1].endswith(" is not declared"):
        missing=error[1][len("Variable "):-len(" is not declared")]
        alternative=suggest(missing,symbols,2 if len(missing)>=6 else 1)
        if alternative:
            for m in parts:
                if m.group()==missing:return replace(m,alternative)
    if error[0]=="Syntax Error" or error[1]=="Unknown Command":
        assign=re.fullmatch(r'(\s*)([^\W\d_]\w*)\s*(?:==|:|:=|\s)\s*([+-]?\d+)(\s*)',raw)
        if assign and assign[2] in symbols:
            return assign[1]+assign[2]+" = "+assign[3]+assign[4]
        if word in ("إذا","اذا") and len(parts)==4 and parts[2].group()=="=":
            return replace(parts[2],"==")
        if word not in COMMANDS and word not in ALIASES and word not in symbols:
            candidates={}
            for name,op in COMMANDS.items():
                if abs(len(word)-len(name))>2:continue
                try:
                    candidate=replace(first,name)
                    parse(scan(candidate))
                    candidates.setdefault(op,name)
                except Problem:pass
            fixed=suggest(word,candidates.values(),2 if len(word)>=5 else 1)
            if not fixed and error[1]=="Unknown Command":
                fixed=suggest(word,COMMANDS)
            if fixed:return replace(first,fixed)
    return ""

def scan(raw, basic=False):
    if basic:
        return classic.scan(raw)
    tokens=[]
    for m in PATTERN.finditer(raw):
        kind,v=m.lastgroup,m.group()
        if kind=="BAD":
            raise Problem("Lexical","Unknown symbol",f"الرمز {v} غير مسموح به.")
        if kind=="ID" and len(v)>64:
            raise Problem("Lexical","Name too long","الحد الأقصى للاسم 64 حرفًا.")
        tokens.append(("KEYWORD" if v in COMMANDS else kind,v))
    if tokens[0][1] in ALIASES and not any(k=="EQ" for k,v in tokens):
        tokens[0]=("KEYWORD",tokens[0][1])
    if tokens[0][0]=="ID" and not any(k=="EQ" for k,v in tokens):
        raise Problem("Lexical","Unknown Command","راجع دليل الأوامر.")
    return tokens

def parse(tokens,basic=False):
    if not basic and tokens[0][0]=="KEYWORD" and tokens[0][1] in ALIASES:
        op=ALIASES[tokens[0][1]]
        tokens=[("KEYWORD", next(w for w,v in COMMANDS.items() if v==op))]+tokens[1:]
    if not basic and COMMANDS.get(tokens[0][1]) in MATH and [k for k,v in tokens[1:]]==["ID","NUM"]:
        if len(tokens[2][1])>100:
            raise Problem("Syntax","Number too long","استخدم عدداً أقصر.")
        return COMMANDS[tokens[0][1]],[tokens[1][1],int(tokens[2][1])]
    if basic or tokens[0][1] not in COMMANDS or tokens[0][1] in classic.COMMANDS:
        return classic.parse(tokens)
    op=COMMANDS[tokens[0][1]]
    kinds=[k for k,v in tokens[1:]]
    args=[v for k,v in tokens[1:]]
    if op=="IF":
        if kinds not in (["ID","CMP","NUM"],["ID","CMP","ID"]):
            raise Problem("Syntax","Invalid condition","مثال صحيح: إذا س >= 10")
    elif kinds!=GRAMMAR[op]:
        raise Problem("Syntax","Invalid command structure","راجع نوع المعاملات وعددها.")
    for i,k in enumerate(kinds):
        if k=="NUM":
            if len(args[i])>100:
                raise Problem("Syntax","Number too long","استخدم عدداً أقصر.")
            args[i]=int(args[i])
    if op=="REPEAT" and not 0<=args[0]<=1000:
        raise Problem("Semantic","Invalid repeat count","اكتب عددًا من 0 إلى 1000.")
    return op,args

def calculate(op,a,b):
    if op=="DIV":
        if b==0:
            raise Problem("Runtime","Division by zero","غيّر قيمة المقسوم عليه إلى عدد غير الصفر.")
        return abs(a)//abs(b)*(-1 if (a<0)!=(b<0) else 1)
    value={"ADD":operator.add,"SUB":operator.sub,"MUL":operator.mul}[op](a,b)
    if value.bit_length()>1024:
        raise Problem("Runtime","Integer too large","قلّل عدد التكرارات أو حجم القيم.")
    return value

def optimize(code):
    """Fold known integer results, remove overwritten writes only before any read.
    Do not move any computation across control flow or possibly failing operations.
    """
    result=[]
    known={}
    writes={}
    for line,op,args in code:
        if op in FLOW:
            known.clear()
            writes.clear()
        if op in MATH:
            x,y=args
            if x in known and (isinstance(y,int) or y in known):
                try:
                    args=[x,calculate(op,known[x],y if isinstance(y,int) else known[y])]
                    op="MOV"
                except Problem:
                    pass
            if op in MATH:
                writes.clear()
                known.pop(x,None)
        if op=="PRINT":
            writes.pop(args[0],None)
        if op=="MOV":
            x,n=args
            if x in writes:
                result[writes[x]]=None
            writes[x]=len(result)
            known[x]=n
        result.append((line,op,args))
    return [r for r in result if r is not None]

def rows(code):
    return [[n,(op+" "+", ".join(map(str,args))).strip()] for n,op,args in code]

def interpret(code,stop=None):
    # Static block pairing; a repeat counter belongs to its opening instruction.
    links,stack={},[]
    for i,(_,op,_) in enumerate(code):
        if op in ("IF","REPEAT"):
            stack.append(i)
        if op=="END":
            start=stack.pop()
            links[start]=i
            links[i]=start
    pc=steps=0
    memory,counters={},{}
    output=[]
    last=[0,"","","",""]
    while pc<len(code) and (stop is None or steps<stop):
        line,op,a=code[pc]
        nxt=pc+1
        key=a[0] if op in MATH+("DECLARE","MOV") else ""
        old=memory.get(key)
        try:
            if steps>=LIMIT:
                raise Problem("Runtime","Step limit reached","قلّل التكرار. الحد 3000 تعليمة منفّذة.")
            if op=="DECLARE": memory[key]=None
            elif op=="MOV": memory[key]=a[1]
            elif op in MATH: memory[key]=calculate(op,old,a[1] if isinstance(a[1],int) else memory[a[1]])
            elif op=="PRINT": output.append([line,a[0],str(memory[a[0]])])
            elif op=="HALT": nxt=len(code)
            elif op=="IF":
                rhs=a[2] if isinstance(a[2],int) else memory[a[2]]
                if not CMP[a[1]](memory[a[0]],rhs): nxt=links[pc]+1
            elif op=="REPEAT":
                if a[0]==0: nxt=links[pc]+1
                else: counters[pc]=a[0]
            elif op=="END":
                start=links[pc]
                if start in counters:
                    counters[start]-=1
                    if counters[start]: nxt=start+1
                    else: del counters[start]
        except Problem as exc:
            exc.line=line
            raise
        steps+=1
        last=[line,rows([code[pc]])[0][1],key,"?" if old is None else str(old),
              str(memory[key]) if key and memory[key]!=None else "?"]
        pc=nxt
    return memory,output,last,steps,pc>=len(code)

def compile_source(source,basic=False,stop=None,lint=False):
    r=dict(tokens=[],tree=[],ir=[],symbols=[],output=[],error=None,optimized=[],
           verified=False,steps=0,done=False,last=[],fix="",lint=lint)
    code,stack,symbols,memory=[],[],{},{}
    line,raw=1,""
    try:
        for line,raw in enumerate(source.splitlines(),1):
            if not raw.strip(): continue
            if code and code[-1][1]=="HALT":
                raise Problem("Syntax","Code after HALT","احذف الأوامر بعد انتهى.")
            tokens=scan(raw,basic)
            r["tokens"].extend([line,v,k] for k,v in tokens)
            op,args=parse(tokens,basic)
            r["tree"].append([line,op," • ".join(map(str,args))])
            if op in ("DECLARE","HALT") and stack:
                raise Problem("Syntax","Invalid block statement","ضع التعريف وانتهى خارج الكتل.")
            if op in ("IF","REPEAT"):
                if len(stack)>=16:
                    raise Problem("Syntax","Nesting limit","الحد الأقصى 16 مستوى.")
                if op=="IF":
                    check(op,[v for v in args if isinstance(v,str) and v not in CMP],symbols,line)
                stack.append((line,{k:s["assigned"] for k,s in symbols.items()}))
            elif op=="END":
                if not stack:
                    raise Problem("Syntax","Unexpected END","لا توجد كتلة مفتوحة.")
                _,before=stack.pop()
                for name,value in before.items(): symbols[name]["assigned"]=value
            else:
                check(op,args[:1] if op in MATH and isinstance(args[1],int) else args,symbols,line)
            operands=[symbols[x]["label"] if isinstance(x,str) and x in symbols else x for x in args]
            code.append((line,op,operands))
        if stack:
            line=stack[-1][0]
            raise Problem("Syntax","Unclosed block","أضف نهاية في سطر مستقل.")
        if not code: raise Problem("Syntax","Empty program","اكتب أمرًا واحدًا على الأقل.")
        if not lint:
            opt=optimize(code)
            r["optimized"]=rows(opt)
            memory,r["output"],r["last"],r["steps"],r["done"]=interpret(code,stop)
            if r["done"]:
                try:
                    alt=interpret(opt)
                    r["verified"]=(memory,r["output"])==alt[:2]
                except Problem:
                    pass
                if not r["verified"]: r["optimized"]=rows(code)
    except Problem as exc:
        r["fix"]=correction(raw,symbols,exc.details,basic)
        if r["fix"]:
            exc.details[2]="هل تقصد «"+r["fix"].strip()+"»؟"
        elif exc.details[1]=="Invalid command structure" and raw.split()[0] in COMMANDS.keys() | ALIASES.keys():
            op=COMMANDS.get(raw.split()[0],ALIASES.get(raw.split()[0]))
            if op in MATH:exc.details[2]="اكتب اسم المتغير الأول ثم اسم متغير آخر أو عددًا صحيحًا."
        r["error"]=[getattr(exc,"line",line)]+exc.details
    r["ir"]=rows(code)
    for name,s in symbols.items():
        v=memory.get(s["label"])
        r["symbols"].append([name,s["label"],s["line"],"?" if v is None else str(v)])
    return r

if __name__=="__main__":
    text=Path(sys.argv[1]).read_text("utf-8-sig") if len(sys.argv)>1 else ""
    if len(sys.argv)==1:
        print("اكتب الأوامر ثم انتهى في سطر مستقل.")
        for row in sys.stdin:
            text+=row
            if row.strip() in ("انتهى","إنتهى","انتهي"):break
    report=compile_source(text)
    for section in ("tokens","tree","ir","symbols","optimized","output"):
        print(section.upper())
        for row in report[section]: print(row[-1] if section=="output" else "  ".join(map(str,row)))
    if report["error"]:
        print(*report["error"])
        sys.exit(1)
