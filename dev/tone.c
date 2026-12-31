// The time of day in a root town: runs inside the game (client 0.1.825a of Dec 31, 2026), in place of a few of its instructions. Built by build_tone.py into ../src/ToneCode.cs.
// The game works out the colour of every corner anew for each picture. While On names a town, the corners of that town's own models get other
// colours from here, made from the ones the game has just read; the game's own memory of the town is never changed. The first two places are behind the
// ones of another addon's night around one spot, so the two can be in at once: the darker of the two colours counts.
// Two more places are there for Inkwell (ChaosGate's cel shading). It brightens and shades the colours after the game's light on them, a dark colour more than a
// bright one, and shades people by the light that was worked out for them, not by what another addon puts in its place. So the day's colours go through the
// light and become the night's after it, and the light on people is dimmed where it is made. Without Inkwell all of it comes to the same.
#include <emmintrin.h>
typedef unsigned char u8; typedef unsigned short u16; typedef unsigned int u32; typedef unsigned long long u64; typedef short i16;
#define ENTRIES 640
#define LAMPS 1024
#define SAME 128872                                                          // where Notes.same is, for the code at the end
#define ROOM 912612                                                       // bytes of room and of mixed (ToneCode.RoomSize; build_tone.py checks it)
#define PUT (*(u8**)(frame+0x440))                                      // 8 bytes of the frame that the game leaves alone: the colours to come after the light, 0 = none
#define LIGHT (*(float**)(frame+0x4F0))
typedef struct { u32 count, room; u64 sum; u16 town, kind; u16 glow, glows; float at[3], unit; } Known;   // a part of a town: corners, where its colours go, how to know it, which town and tint (+256: it moves, so it is known by its colours alone), its first lamp (0 = none) and how many, where it stands, what one of its numbers is
typedef struct { float at[3], box, radius, colour[3]; } Glow;           // a lamp: where in the town, how far to each side at most (0 = all round; so a shop's lamp stays inside), how far it shines, its colour
typedef struct { float lamp[21]; float pad[3]; } Lamp;                  // the light on a person: 3 directions, 3 colours, the light from all sides
typedef struct { volatile u32 count,all; u32 none[2]; float at[16]; } Follow;    // where the game has just drawn a part
typedef struct {                                                        // shared with the plugin (src/Tone.cs)
    u32 on, next;                                                       // the town, 0 = none; goes round Lamp
    volatile u32 version, seen;                                         // the plugin raises it after a change (never 0); goes up with every part that was changed
    u8* room; u8* mixed;                                                // memory for the colours, and for the ones mixed with another addon's
    u32 many, glare;                                                    // how many of known are used; 1 = the sun has no glare
    float all[4], sun[4], is[4];                                        // on people: the light from all sides, the sun's; what the sun's colour is like: green and blue for 1 of red
    float tint[16][4];                                                  // by Known.kind: red, green, blue, alpha. Kind 0 is the sky, by height, below
    float sky[8][4];                                                    // height in the part's own numbers, red, green, blue; going up
    Glow glow[48];                                                      // the first is no lamp: its box = how far the ground of Mac Anu is evened out
    u32 made[ENTRIES];                                                  // for which version the colours of a part were made
    Known known[ENTRIES];
    Lamp lamps[LAMPS];
    Follow follow[5];                                                   // the first: a part that stands still (Known.kind has 512; all = how many of the others so far); then the last four drawn of what moves (1024): the airship, the gondolas. 2048: no other colours, only this
    struct { u64 picture, who; u32 made, left; volatile u32 again, none; } same;   // which picture it is, for what the last ones were made, how many are still to be made anew; the plugin raises again
} Notes;
typedef struct { u64 cap; void* at; u64 count; } Vec;
typedef struct { Vec corners, normals, flags, colours, uv; u8 rest[0xC8-5*24]; } Part;   // a part of a model, as the game keeps it

static inline float root(float x){ __asm__("sqrtss %0,%0":"+x"(x)); return x; }
__attribute__((noinline)) static u64 some(u64 x,const u8* p,u64 n){                               // both ends are enough to know a part by
    for(int end=0;end<2;end++){ const u8* q=end?p+n-(n<512?n:512):p; for(u64 k=(n<512?n:512)/8;k;k--,q+=8){ x=(x^*(const u64*)q)*0x9E3779B97F4A7C15ull; x=x<<23|x>>41; } }
    return x;
}
__attribute__((noinline,optimize("Os"))) static void make(u8* to,const u8* day,const Part* m,const Notes* n,const Known* w){
    const i16* p=m->corners.at; const float* t=n->tint[w->kind&15]; const Glow *first=&n->glow[w->glow],*end=first+(w->glow?w->glows:0); float s[3],even=w->town==1&&(w->kind&15)==2?n->glow[0].box:0;
    for(u64 i=0;i<m->colours.count;i++,day+=4,to+=4,p+=3){
        if(!(w->kind&15)){
            int k=0; while(k<6&&p[2]>=n->sky[k+1][0]) k++;
            const float *a=n->sky[k],*b=n->sky[k+1]; float f=b[0]>a[0]?(p[2]-a[0])/(b[0]-a[0]):0; f=f<0?0:f>1?1:f;
            for(int c=0;c<3;c++) s[c]=a[c+1]+(b[c+1]-a[c+1])*f;
        }else for(int c=0;c<3;c++) s[c]=t[c];
        for(const Glow* g=first;g<end;g++){
            float x=p[0]*w->unit+w->at[0]-g->at[0],y=p[1]*w->unit+w->at[1]-g->at[1],z=p[2]*w->unit+w->at[2]-g->at[2],r=x*x+y*y+z*z; if(r>=g->radius*g->radius) continue;
            if(g->box>0&&(x*x>g->box*g->box||y*y>g->box*g->box||z*z>g->box*g->box)) continue;
            float f=1-root(r)/g->radius; f*=1.3f-.3f*f; for(int c=0;c<3;c++) s[c]+=f*g->colour[c];
        }
        // its ground (0, and 300 on the squares) has the low sun and the shadows of houses painted in; at night the lamps made that a hard line across the pavement
        if(even>0){ float z=p[2]*w->unit+w->at[2]; if((z>-2&&z<2)||(z>298&&z<302)){ u32 l=day[0]+2*day[1]+day[2]; float f=1+even*(208.f/(l<80?80:l)-1); for(int c=0;c<3;c++) s[c]*=f; } }
        for(int c=0;c<3;c++){ float v=day[c]*s[c]+.5f; to[c]=v>255?255:(u8)v; }
        to[3]=(u8)(day[3]*(w->kind&15?t[3]:1)+.5f);
    }
}
// q = three colours of light and the one from all sides
__attribute__((noinline,optimize("Os"))) static int suns(const Notes* n,const float* q,const float* by,char* is){      // which of them is the sun; by: what it was multiplied with
    int any=0; for(int k=0;k<3;k++,q+=3){
        float r=q[0]/by[0],dg=q[1]/by[1]-r*n->is[0],db=q[2]/by[2]-r*n->is[1],e=r*.03f;
        any|=is[k]=r>0&&dg<e&&dg>-e&&db<e&&db>-e;
    }
    return any;
}
static const float One[3]={1,1,1};
// in the function that works out the light where a person stands (0x140FD4A20), at its end
__attribute__((ms_abi,used,optimize("Os"),section(".text.a"))) void light(Notes* n,float* l){
    if(!*(volatile u32*)&n->on) return;
    float* q=l+9; char is[3]; int any=suns(n,q,One,is);
    for(int k=0;k<3;k++) if(is[k]||!any) for(int c=0;c<3;c++) q[3*k+c]*=n->sun[c];                       // the lamps of the shops stay as they are
    for(int c=0;c<3;c++) q[9+c]*=n->all[c];
}
// after the light on the corners: frame+0x288 = their colours, 4 numbers each
__attribute__((ms_abi,used,section(".text.a"))) void after(Notes* n,u8* frame){
    // the game's own haze on what is far away. It keeps the colour of the day, so at night the far houses were white and the water before them was not.
    // Bit 18 of how the part is drawn: with haze. Only that: how much haze goes the other way round (255 = none), and without the pointer at +0x520 it is 0, so all is haze (0.7.2)
    if(*(volatile u32*)&n->on) *(u32*)(frame+0x510)&=~(1u<<18);
    const u8 *to=PUT,*day=*(u8**)frame; u64 c=*(u64*)(frame+8);
    if(!to||!day||((u64)to-(u64)n->room>=ROOM&&(u64)to-(u64)n->mixed>=ROOM)) return;
    PUT=0; if(*(u64*)(frame+0x290)!=c) return;
    float* x=*(float**)(frame+0x288); const __m128i zero=_mm_setzero_si128(); const __m128 one=_mm_set1_ps(1),most=_mm_set1_ps(255);
    #define FOUR(p) _mm_cvtepi32_ps(_mm_unpacklo_epi16(_mm_unpacklo_epi8(_mm_cvtsi32_si128(*(const int*)(p)),zero),zero))
    for(;c;c--,x+=4,to+=4,day+=4){ __m128 v=_mm_loadu_ps(x); _mm_storeu_ps(x,_mm_min_ps(_mm_max_ps(v,most),_mm_div_ps(_mm_mul_ps(v,FOUR(to)),_mm_max_ps(FOUR(day),one)))); }
}
// frame = that of the game's function, m = the part it draws
__attribute__((ms_abi,used,optimize("Os"),section(".text.a"))) void picture(Notes* n,u8* frame,const Part* m){
    PUT=0; u32 on=*(volatile u32*)&n->on; if(!on) return;                          // only the plugin turns it on, when the game says that it draws a root town: fields have some of the same parts, so these can't tell
    const float* light=LIGHT;
    // the presents under the snowman have no colours of their own, they are lit like people (or plain grey without a light): known by their corners alone
    const Known* gift=0;
    if(on==1&&m->corners.count&&!m->colours.count&&n->room) for(u32 i=0;i<n->many;i++){ const Known* w=&n->known[i]; if(w->kind==6&&w->count==m->corners.count){ u64 s=some(w->count,m->corners.at,w->count*6ull); s^=s>>32; if(s==w->sum){ gift=w; break; } } }
    if(gift&&!light&&!*(u64*)frame){
        u8* to=n->room+gift->room*4ull; for(u32 i=0;i<gift->count;i++,to+=4){ for(int c=0;c<3;c++){ float v=128*n->tint[6][c]+.5f; to[c]=v>255?255:(u8)v; } to[3]=128; }
        *(u8**)frame=n->room+gift->room*4ull; *(u64*)(frame+8)=gift->count; n->seen++; return;
    }
    if(light){                                                          // dimmed already, see above; only the presents have a light of their own
        if(!gift) return;
        Lamp* l=&n->lamps[__sync_fetch_and_add(&n->next,1)%LAMPS]; int k,c; const float* t=n->tint[6];
        for(k=0;k<21;k++) l->lamp[k]=light[k];
        float* q=l->lamp+9; char is[3]; for(c=0;c<3;c++) if(n->sun[c]<.001f||n->all[c]<.001f) return;
        int any=suns(n,q,n->sun,is);
        for(k=0;k<3;k++) if(is[k]||!any) for(c=0;c<3;c++) q[3*k+c]*=t[c]/n->sun[c];
        for(c=0;c<3;c++) q[9+c]*=t[c]/n->all[c];
        LIGHT=l->lamp; const float** own=(const float**)(frame+0x458); if(*own==light) *own=l->lamp;       // the caller's rsi, which Inkwell goes by
        return;
    }
    u64 c=m->corners.count; const u8* other=*(u64*)frame&&*(u64*)(frame+8)==c?*(const u8**)frame:0;
    if(!n->room||!c||m->colours.count!=c||(*(u64*)frame&&!other)) return;
    u64 s=0,z=0; int have=0; u32 v=n->version;
    for(u32 i=0;i<n->many;i++){ const Known* w=&n->known[i]; if(w->count!=c||w->town!=on) continue;
        if(!have){ s=some(some(c,m->corners.at,c*6),m->colours.at,c*4); s^=s>>32; z=some(c,m->colours.at,c*4); z^=z>>32; have=1; }
        if(w->sum!=(w->kind&256?z:s)) continue;
        if(w->kind&1536){                                               // both with the same view in them, so one tells where the other is
            const float* x=*(float**)(frame+0x4D8);
            if(x){ Follow* f=&n->follow[w->kind&512?0:1+(n->follow[0].all&3)]; for(int k=0;k<16;k++) f->at[k]=x[k]; f->count++; if(w->kind&1024) n->follow[0].all++; }
            if(w->kind&2048) return;
        }
        u8* to=n->room+w->room*4ull;
        // Mac Anu at Christmas: the game brings colours of its own for the winter sky, and those are what day and night go by. Few corners, so made each time
        if(other&&on==1){ make(to,other,m,n,w); n->made[i]=0; }
        else if(n->made[i]!=v){ make(to,m->colours.at,m,n,w); n->made[i]=v; }
        if(other&&on!=1){ u8* x=n->mixed+w->room*4ull; for(u64 k=0;k<c*4;k++) x[k]=to[k]<other[k]?to[k]:other[k]; to=x; }
        PUT=to; *(const u8**)frame=other&&on==1?other:m->colours.at; *(u64*)(frame+8)=c; n->seen++;
        return;
    }
}
__asm__(
".intel_syntax noprefix\n"
".section .text.0,\"ax\"\n"
"start: .long colours-start, glare-start, after_-start, light_-start, same-start, table-start\n"
".balign 16\n"
// in place of movss xmm0,[rax+4], where every way through the function that draws a part of a model comes together: r15 = the part
"colours: sub rsp,0xA0\n"
" mov [rsp+0x20],rax\n mov [rsp+0x28],rcx\n mov [rsp+0x30],rdx\n mov [rsp+0x38],r8\n mov [rsp+0x40],r9\n mov [rsp+0x48],r10\n mov [rsp+0x90],r11\n"
" movups [rsp+0x50],xmm1\n movups [rsp+0x60],xmm2\n movups [rsp+0x70],xmm3\n movups [rsp+0x80],xmm4\n"
" mov rcx,[rip+notes]\n mov rdx,rbp\n mov r8,r15\n call picture\n"
" movups xmm1,[rsp+0x50]\n movups xmm2,[rsp+0x60]\n movups xmm3,[rsp+0x70]\n movups xmm4,[rsp+0x80]\n"
" mov rax,[rsp+0x20]\n mov rcx,[rsp+0x28]\n mov rdx,[rsp+0x30]\n mov r8,[rsp+0x38]\n mov r9,[rsp+0x40]\n mov r10,[rsp+0x48]\n mov r11,[rsp+0x90]\n"
" add rsp,0xA0\n movss xmm0,dword ptr [rax+4]\n jmp [rip+colours_back]\n"
// in place of mov [rdi+3A4h],eax, the last thing before the game looks whether the sun's glare is drawn: past it, if there is to be none
"glare: mov dword ptr [rdi+0x3A4],eax\n push rax\n mov rax,[rip+notes]\n cmp dword ptr [rax+0x24],0\n pop rax\n jne 1f\n jmp [rip+glare_back]\n"
"1: jmp [rip+no_glare]\n"
// in place of lea rcx,[rbp+0ACh], where the colours after the light come together again; rax is in use
"after_: sub rsp,0x30\n mov [rsp+0x20],rax\n mov rcx,[rip+notes]\n mov rdx,rbp\n call after\n mov rax,[rsp+0x20]\n add rsp,0x30\n lea rcx,[rbp+0xAC]\n jmp [rip+after_back]\n"
// in place of movaps xmm7,[rsp+90h], where the light on a person is done; rax = that light, and the function's answer
"light_: sub rsp,0x30\n mov [rsp+0x20],rax\n mov rcx,[rip+notes]\n mov rdx,rax\n call light\n mov rax,[rsp+0x20]\n add rsp,0x30\n movaps xmm7,[rsp+0x90]\n jmp [rip+light_back]\n"
// in place of movzx eax,byte ptr [rsi+1BBh], the last thing but a few that the game compares: rdi = how a part of a model is to be drawn, rsi = how it was in the picture before.
// When all is alike it takes the corners of that picture, colours and all. So as long as the view stood still, the town kept the light of the moment in which it had come to rest.
// Now the next two pictures after a change here are made anew. +7B0h of what draws counts the pictures; all of this runs on one thread.
"same: mov rcx,[rbp+0xD58]\n mov rdx,[rcx+0x7B0]\n mov rax,[rip+notes]\n"
" cmp rdx,[rax+128872]\n jne 1f\n cmp rcx,[rax+128880]\n je 3f\n"
"1: mov [rax+128872],rdx\n mov [rax+128880],rcx\n mov ecx,[rax]\n shl ecx,28\n add ecx,[rax+8]\n mov edx,[rax+128896]\n shl edx,16\n add ecx,edx\n"
" cmp ecx,[rax+128888]\n mov [rax+128888],ecx\n je 2f\n mov dword ptr [rax+128892],3\n"
"2: cmp dword ptr [rax+128892],0\n je 3f\n dec dword ptr [rax+128892]\n"
"3: cmp dword ptr [rax+128892],0\n jne 4f\n movzx eax,byte ptr [rsi+0x1BB]\n jmp [rip+same_back]\n"
"4: mov r14,[rbp+0xD58]\n mov r13,[rbp+0xD10]\n jmp [rip+anew]\n"
".balign 8\n"
"table: \nnotes: .quad 0\ncolours_back: .quad 0\nglare_back: .quad 0\nafter_back: .quad 0\nlight_back: .quad 0\nsame_back: .quad 0\nanew: .quad 0\nno_glare: .quad 0\n"
".text\n.att_syntax\n");
_Static_assert(__builtin_offsetof(Notes,glare)==0x24,"glare"); _Static_assert(__builtin_offsetof(Notes,same)==SAME,"same");
