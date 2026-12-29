SECTIONS { . = 0; .all : { *(.text.0) *(.text.a) *(.text*) *(.rodata*) *(.data*) } /DISCARD/ : { *(.eh_frame*) *(.comment*) *(.note*) } }
