/*
 * The MIT License (MIT)
 *
 * Copyright (c) 2026 Ha Thach (tinyusb.org)
 *
 * Permission is hereby granted, free of charge, to any person obtaining a copy
 * of this software and associated documentation files (the "Software"), to deal
 * in the Software without restriction, including without limitation the rights
 * to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
 * copies of the Software, and to permit persons to whom the Software is
 * furnished to do so, subject to the following conditions:
 *
 * The above copyright notice and this permission notice shall be included in
 * all copies or substantial portions of the Software.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
 * FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
 * AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
 * LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
 * OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
 * THE SOFTWARE.
 *
 */

// One-way document stream. No diagnostics or commands on the CDC channel.

#include <stdlib.h>
#include <stdio.h>
#include <string.h>

#include "bsp/board_api.h"
#include "tusb.h"

#include "usb_descriptors.h"
#include "identity.h"

// -------------------------------------------------------------------+
// Tasks
// -------------------------------------------------------------------+

static uint8_t pending[512];
static uint32_t offset, end;

void tud_mount_cb(void) {
  offset = end = 0;
}

static void printer_to_cdc_task(void) {
  // Leave OUT backpressured until the selected receiver asserts DTR.
  if (!tud_cdc_connected()) return;
  uint32_t space = tud_cdc_write_available();
  if (offset == end && space && tud_printer_read_available()) {
    offset = 0;
    end = tud_printer_read(pending, TU_MIN(space, sizeof pending));
  }
  if (offset < end && space) {
    offset += tud_cdc_write(pending + offset, TU_MIN(end - offset, space));
  }
  tud_cdc_write_flush();
}

int main(void) {
  board_init();
  // init device stack on configured roothub port
  tusb_rhport_init_t dev_init = {.role = TUSB_ROLE_DEVICE, .speed = TUSB_SPEED_AUTO};
  tusb_init(BOARD_TUD_RHPORT, &dev_init);
  board_init_after_tusb();

  while (1) {
    tud_task();             // tinyusb device task
    printer_to_cdc_task();  // forward printer data to CDC
  }
}

//--------------------------------------------------------------------+
// Printer callbacks
//--------------------------------------------------------------------+

void tud_printer_soft_reset_cb(uint8_t itf) {
  (void)itf;
  offset = end = 0;
  tud_cdc_write_clear();
}

// IEEE 1284 Device ID: first 2 bytes are big-endian total length (including the 2 length bytes).
// The rest is the Device ID string using standard abbreviated keys.
enum { id_length = 2 + sizeof(PRINTER_ID) - 1 };
static const struct {
  uint8_t length[2];
  char text[sizeof(PRINTER_ID)];
} printer_device_id = {
  { id_length >> 8, id_length & 0xff }, PRINTER_ID
};

TU_VERIFY_STATIC(sizeof(printer_device_id) - 1 == id_length, "device ID length mismatch");

uint8_t const *tud_printer_get_device_id_cb(uint8_t itf) {
  (void)itf;
  return (uint8_t const *)&printer_device_id;
}
