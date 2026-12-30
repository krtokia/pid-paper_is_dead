.section .rodata.setup_image,"a",%progbits
.balign 4
.global setup_image
.type setup_image,%object
setup_image:
.incbin "setup.img"
.size setup_image, . - setup_image
.if (. - setup_image) != 2880 * 512
.error "Unexpected FAT12 volume size"
.endif
