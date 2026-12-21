"""Recover LATM from test RTP datagrams and verify decoded test tone."""
from pathlib import Path
import wave, struct, subprocess, sys
raw=Path('AAC.bin').read_bytes()
pos=0
frames=0
seq=None
timestamp=None
au=bytearray()
loas=bytearray()
while pos<len(raw):
    length=int.from_bytes(raw[pos:pos+2],'big')
    pos+=2
    p=raw[pos:pos+length]
    pos+=length
    assert len(p)==length and 12<length<=679 and p[0]==128
    n,t=struct.unpack_from('>HI',p,2)
    if seq is not None:
        assert seq==n and timestamp==t
    seq=(n+1)&65535
    timestamp=t
    au.extend(p[12:])
    if p[1]&128:
        assert len(au)<8192
        loas.extend((0x56e000|len(au)).to_bytes(3,'big'))
        loas.extend(au)
        au.clear()
        frames+=1
        timestamp=(t+1024)&0xffffffff
assert frames>115 and not au
Path('test.latm').write_bytes(loas)
subprocess.run(['ffmpeg','-loglevel','error','-xerror','-y','-f','loas','-i','test.latm','decoded-aac.wav'],check=True)
for name in ['decoded-aac.wav','decoded.wav', *sys.argv[1:]]:
    with wave.open(name,'rb') as f:
        assert f.getnchannels()==2 and f.getframerate()==48000 and f.getsampwidth()==2
        assert f.getnframes()>120000
        f.setpos(24000)
        samples=struct.unpack('<96000h',f.readframes(48000))[::2]
        crossings=sum(a<0<=b for a,b in zip(samples,samples[1:]))
        assert abs(crossings-997)<5 and max(samples)>200
        print(name, 'decoded tone Hz:',crossings,'frames:',f.getnframes())
print('AAC LATM access units:',frames)
