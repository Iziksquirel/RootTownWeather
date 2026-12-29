# Usage: python3 build.py. Assembles sky.asm (NASM) and compiles tone.c (GCC, x86-64 Linux), and puts the machine code into SkyCode.cs and ToneCode.cs.
# python3 build.py check: changes nothing, only says whether it is what stands there.
import re,subprocess,sys,tempfile
from os.path import dirname,abspath,join
here=dirname(abspath(__file__)); t=tempfile.mkdtemp()
subprocess.check_call(['nasm','-f','bin',join(here,'sky.asm'),'-o',join(t,'sky.bin')])
subprocess.check_call('gcc -O2 -mno-red-zone -ffreestanding -fno-stack-protector -fno-asynchronous-unwind-tables -fcf-protection=none -fno-tree-vectorize -fno-tree-loop-distribute-patterns -fno-tree-slp-vectorize -fPIC -fvisibility=hidden -Wall -c'.split()+[join(here,'tone.c'),'-o',join(t,'tone.o')])
subprocess.check_call(['ld','-T',join(here,'flat.ld'),'--oformat','binary',join(t,'tone.o'),'-o',join(t,'tone.bin')])
for part in ('sky','tone'):
    b=open(join(t,part+'.bin'),'rb').read(); assert len(b)<=4096              # ChaosGate's most for one block
    f=join(here,'../RootTownWeather',part.capitalize()+'Code.cs'); s=open(f).read()
    rows=(',\n'+' '*8).join(', '.join(f'0x{c:02X}' for c in b[i:i+24]) for i in range(0,len(b),24))
    new=re.sub(r'(byte\[\] Code =\n    \[\n        ).*?(\n    \];)',lambda m:m[1]+rows+m[2],s,count=1,flags=re.S)
    print(part,len(b),'bytes','as in the source' if new==s else 'different')
    if sys.argv[1:]!=['check']: open(f,'w').write(new)
