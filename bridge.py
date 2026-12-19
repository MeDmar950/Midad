import sys,json
from compiler import compile_source
if __name__=="__main__":
    source=sys.stdin.buffer.read().decode("utf-8-sig")
    step=int(sys.argv[1]) if len(sys.argv)>1 else -1
    print(json.dumps(compile_source(source,stop=step if step>=0 else None,lint=step==-2)))
