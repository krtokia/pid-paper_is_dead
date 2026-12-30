#pragma once

#define PRINTER_MAKER "Paper Is Dead"
#define PRINTER_MODEL "PID-2350"
#define PRINTER_NAME PRINTER_MODEL
#define CDC_NAME PRINTER_NAME " CDC"
#define PRINTER_ID "MFG:" PRINTER_MAKER ";MDL:" PRINTER_MODEL ";CMD:PS;CLS:PRINTER;"

_Static_assert(sizeof(CDC_NAME) - 1 <= 32, "USB string is too long");
