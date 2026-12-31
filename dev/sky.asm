; Root Town - Weather and Time: lets a root town draw the addon's own see-through triangles in its world (stars, moon, meteors, constellations, fog).
; Assembled by build.py into src/SkyCode.cs. All game addresses are for client 0.1.825a of Dec 31, 2026. What is drawn is decided by the plugin (src/Sky.cs).
bits 64
default rel
; --- the notes, shared with the plugin (src/GameSky.cs) ---
N_TOWN  equ 0x00                        ; the town to draw in, as the game counts them (3 = Carmina Gadelica), 0 = none
N_SEEN  equ 0x04                        ; goes up with every picture of any root town
N_OBJECT equ 0x08                       ; the town's object, as of that picture
N_BRIGHT equ 0x10                       ; what each list is marked with while the sky is bright, else 0
N_LIVE  equ 0x14                        ; pictures for which the triangles are still drawn; the plugin keeps it up
N_CANDLE equ 0x18                       ; how many triangles each of the four lists has, drawn one after the other (dwords), at +10h the step they are made for (as N_SEEN counts), at +20h their corners
N_CALL  equ 0x20                        ; what to call once, before the first picture of a town: the plugin then hangs its triangles right away. 0 = nothing
N_BUSY  equ 0x28                        ; not 0 while that is running
; A corner (20h bytes): x, y, z in the world as of that step, colour (red, green, blue, alpha; alpha 80h covers all), and how far it has moved since the step before (x, y, z, 0).
        dd sky, table - $$, shine       ; offsets for the plugin
        align 16
; In the middle of what a root town draws: r8 = the town, rbp = the game's frame, its drawing list at +670h, its view x projection at [+F70h].
; Not at the end of the same function, so that another addon can hang something there.
MARK    equ 0x594B53                    ; "SKY"
W       equ 0x20
L       equ 0x30                        ; the finished list: capacity, pointer, count
sky:    push rax
        push rcx
        push rdx
        push r8
        push r9
        push r10
        push r11
        push rbx
        sub rsp, 0x80
        movups [rsp+0x20], xmm0
        movups [rsp+0x30], xmm1
        movups [rsp+0x40], xmm2
        movups [rsp+0x50], xmm3
        movups [rsp+0x60], xmm4
        movups [rsp+0x70], xmm5
        mov rbx, [notes]
        mov [rbx+N_OBJECT], r8
        inc dword [rbx+N_SEEN]
        movzx eax, word [r8+0x7D08]     ; which town it is
        test eax, eax
        jz .no
        cmp qword [rbx+N_CALL], 0
        je .have
        lock inc dword [rbx+N_BUSY]     ; first this, so the plugin never leaves in between
        xor edx, edx
        xchg [rbx+N_CALL], rdx
        test rdx, rdx
        jz .free
        mov rcx, r8
        mov rbx, rsp
        and rsp, -16
        sub rsp, 0x20
        call rdx
        mov rsp, rbx
        mov rbx, [notes]
.free:  lock dec dword [rbx+N_BUSY]
        mov r8, [rsp+0xA0]              ; the town, as pushed above
        movzx eax, word [r8+0x7D08]
.have:  cmp eax, [rbx+N_TOWN]
        jne .no
        lea rcx, [rbp+0x670]
        call hang
.no:    movups xmm0, [rsp+0x20]
        movups xmm1, [rsp+0x30]
        movups xmm2, [rsp+0x40]
        movups xmm3, [rsp+0x50]
        movups xmm4, [rsp+0x60]
        movups xmm5, [rsp+0x70]
        add rsp, 0x80
        pop rbx
        pop r11
        pop r10
        pop r9
        pop r8
        pop rdx
        pop rcx
        pop rax
        cmp qword [r8+0x6F88], -1       ; what was here
        jmp [town_back]
hang:   mov rax, [notes]
        cmp dword [rax+N_LIVE], 0
        je .none
        dec dword [rax+N_LIVE]
        mov rax, [rax+N_CANDLE]
        test rax, rax
        jz .none
        push rbx
        push rsi
        push rdi
        push r12
        push r13
        push r14
        push r15
        sub rsp, 0x70
        mov rbx, rcx
        mov rsi, rax
        xor edx, edx
        mov r8d, 4*0x90
        call [alloc]
        test rax, rax
        jz .end
        mov [rsp+L+8], rax
        mov rdi, rax                    ; rdi = the next entry
        mov r12, [rbx+0x1E8]            ; the camera as it moves from one step to the next, or 0
        lea r13, [rsi+0x20]             ; r13 = corners
        mov rax, [notes]                ; how many steps later it is than the set was made for: 0, or more when the plugin missed some
        mov eax, [rax+N_SEEN]
        sub eax, [rsi+0x10]
        cvtsi2ss xmm0, eax
        movss [rsp+0x50], xmm0
        xor r14d, r14d                  ; r14 = which list: one holds 8,190 corners at most
        xor r15d, r15d                  ; r15 = entries
.kind:  mov r8d, [rsi+r14*4]
        test r8d, r8d
        jz .next
        mov rcx, rdi
        mov rdx, r13
        mov r9, [rbp+0xF70]             ; the town's view x projection
        movss xmm3, [rsp+0x50]
        call place
        mov qword [rdi+0x18], -1        ; no texture
        xorps xmm0, xmm0
        movups [rdi+0x20], xmm0
        movups [rdi+0x30], xmm0
        movups [rdi+0x40], xmm0
        movups [rdi+0x50], xmm0
        movups [rdi+0x60], xmm0
        movups [rdi+0x70], xmm0
        movups [rdi+0x80], xmm0
        mov rax, 0x01BF000001FF0000     ; the whole screen
        mov [rdi+0x58], rax
        mov eax, 0x0200                 ; only where nothing is nearer
        mov [rdi+0x60], ax
        mov dword [rdi+0x67], 0x01000100 ; drawn over by its alpha
        mov word [rdi+0x6C], 0xFF00
        mov word [rdi+0x70], 0x0201     ; triangles
        mov byte [rdi+0x88], 2
        mov rax, [notes]
        mov eax, [rax+N_BRIGHT]
        mov [rdi+0x63], eax             ; the colour of the haze, which the game reads only with bit 0 of the byte before set
        test r12, r12
        jz .full
        xor edx, edx
        mov r8d, 0x40
        call [alloc]
        test rax, rax
        jz .full
        inc qword [r12]
        mov ecx, [rsi+r14*4]
        mov qword [rax], 1              ; the game counts who holds it in the first 10h bytes
        mov qword [rax+8], 1            ; and hands out what comes after them
        mov qword [rax+0x10], 0
        mov [rax+0x18], r13
        mov [rax+0x20], rcx
        mov [rax+0x28], r12
        mov ecx, [rsp+0x50]
        mov [rax+0x30], ecx
        mov [rdi+0x78], rax
        lea rax, [again]
        mov [rdi+0x80], rax
        mov byte [rdi+0x88], 1
.full:  add rdi, 0x90
        inc r15
.next:  mov eax, [rsi+r14*4]
        lea rax, [rax+rax*2]
        shl rax, 5
        add r13, rax
        inc r14d
        cmp r14d, 4
        jb .kind
        mov qword [rsp+L], 4
        mov [rsp+L+0x10], r15
        mov rcx, rbx
        mov edx, 0x0C                   ; where the lights are drawn too
        lea r8, [rsp+L]
        call [draw_world]
.end:   add rsp, 0x70
        pop r15
        pop r14
        pop r13
        pop r12
        pop rdi
        pop rsi
        pop rbx
.none:  ret

; Places triangles on the screen. rcx = the list for the corners (capacity, pointer, count), rdx = corners, r8 = how many triangles, r9 = view x projection,
; xmm3 = how many steps after the one they were made for; between two steps this is a fraction, so that they move as evenly as the camera
place:  push rbx
        push rsi
        push rdi
        push r12
        sub rsp, 0x28
        mov rbx, rcx
        mov rsi, rdx
        mov rdi, r8
        mov r12, r9
        movss [rsp+0x20], xmm3
        mov qword [rbx], 0
        mov qword [rbx+8], 4
        mov qword [rbx+0x10], 0
        test rdi, rdi
        jz .out
        lea r8, [rdi+rdi*8]
        shl r8, 3                       ; 3 corners of 18h bytes
        xor edx, edx
        call [alloc]
        test rax, rax
        jz .out
        mov [rbx+8], rax
        lea rcx, [rdi+rdi*2]
        mov [rbx], rcx
        movss xmm3, [rsp+0x20]
        movups xmm4, [r12]
        movups xmm5, [r12+0x10]
        xor r10d, r10d                  ; corners that are done
.next:  xor ecx, ecx
        mov r11, rax
.corner: movss xmm0, [rsi+0x10]
        mulss xmm0, xmm3
        addss xmm0, [rsi]
        shufps xmm0, xmm0, 0
        mulps xmm0, xmm4
        movss xmm1, [rsi+0x14]
        mulss xmm1, xmm3
        addss xmm1, [rsi+4]
        shufps xmm1, xmm1, 0
        mulps xmm1, xmm5
        addps xmm0, xmm1
        movss xmm1, [rsi+0x18]
        mulss xmm1, xmm3
        addss xmm1, [rsi+8]
        shufps xmm1, xmm1, 0
        movups xmm2, [r12+0x20]
        mulps xmm1, xmm2
        addps xmm0, xmm1
        movups xmm2, [r12+0x30]
        addps xmm0, xmm2
        movaps xmm1, xmm0
        shufps xmm1, xmm1, 0xFF         ; the distance
        comiss xmm1, [closest]
        jbe .gone
        divps xmm0, xmm1
        movaps xmm2, xmm0
        addps xmm2, [middle]
        movlps [r11], xmm2
        movhlps xmm0, xmm0
        mulss xmm0, [sixteen]
        cvttss2si rdx, xmm0
        test rdx, rdx
        jns .above
        xor edx, edx
.above: mov r8d, 0xFFFFFFFF
        cmp rdx, r8
        cmova rdx, r8
        mov [r11+8], edx
        mov qword [r11+0x0C], 0
        mov edx, [rsi+0x0C]
        mov [r11+0x14], edx
        add rsi, 0x20
        add r11, 0x18
        inc ecx
        cmp ecx, 3
        jb .corner
        mov rax, r11
        add r10, 3
        jmp .done
.gone:  mov edx, 3                      ; a triangle with a corner behind the camera isn't drawn
        sub edx, ecx
        shl edx, 5
        add rsi, rdx
.done:  dec rdi
        jnz .next
        mov [rbx+0x10], r10
.out:   add rsp, 0x28
        pop r12
        pop rdi
        pop rsi
        pop rbx
        ret

; The game asks for the corners between two of its steps. rcx = what hang left there, xmm1 = how far between (0 = the step before, 1 = this one), r8 = the list to fill
move:   push rbx
        push rsi
        sub rsp, 0xD8
        mov rbx, rcx
        mov rsi, r8
        xorps xmm0, xmm0                ; the camera stays within the two steps, so what falls does too
        maxss xmm1, xmm0
        minss xmm1, [one]
        movss [rsp+0x28], xmm1
        lea rcx, [rsp+0x50]
        mov rdx, [rbx+0x18]
        add rdx, 0x10
        movaps xmm2, xmm1
        call [camera]
        lea rcx, [rsp+0x30]
        mov rdx, [rbx+8]
        mov r8, [rbx+0x10]
        lea r9, [rsp+0x90]
        movss xmm3, [rsp+0x28]
        subss xmm3, [one]
        addss xmm3, [rbx+0x20]
        call place
        cmp qword [rsi], 0
        je .fill
        mov rcx, [rsi+8]
        call free
.fill:  movups xmm0, [rsp+0x30]
        movups [rsi], xmm0
        mov rax, [rsp+0x40]
        mov [rsi+0x10], rax
        add rsp, 0xD8
        pop rsi
        pop rbx
        ret

; The same, for the last time
last:   push rbx
        sub rsp, 0x20
        mov rbx, rcx
        call move
        mov rcx, rbx
        add rsp, 0x20
        pop rbx
        jmp [drop_lights]

; Where the game hands a list on to be drawn: rdx = its entry, eax = how the shader is to draw it, ecx = goes to [rbp+4F0h]. The game's shader has no use for bit 31. With Inkwell on
; ChaosGate takes it for "no source of glow", so the bright sky doesn't shine over the houses before it. Any thread; only eax may change
shine:  cmp dword [rdx+0x63], MARK
        jne .as
        test byte [rdx+0x62], 1
        jnz .as
        or eax, 0x80000000
.as:    mov [rbp+0x4F0], ecx            ; what was here
        jmp [shine_back]

; Gives memory back to the game's heap. rcx = memory
free:   push rbx
        sub rsp, 0x20
        mov rbx, rcx
        mov rax, [heap]
        call [rax]
        mov rcx, rax
        xor edx, edx
        mov r8, rbx
        mov rax, [heap_free]
        call [rax]
        add rsp, 0x20
        pop rbx
        ret

        align 16
middle: dd -1792.0, -1824.0, 0, 0
closest: dd 40.0
sixteen: dd 16.0
one:    dd 1.0
        align 8
table:
notes:          dq 0
alloc:          dq 0
heap:           dq 0
heap_free:      dq 0
draw_world:     dq 0
town_back:      dq 0
camera:         dq 0
shine_back:     dq 0
again:
drop_lights:    dq 0
                dq 0x28, 8, last-$$, move-$$, move-$$   ; the plugin adds where the block is to the last three
