#include <assert.h>
#include "../../firmware/setup_msc.c"

const uint8_t setup_image[BLOCK_COUNT * BLOCK_SIZE] = {42, 43};

int main(void) {
  uint32_t blocks;
  uint16_t size;
  uint8_t buf[512] = {0};
  tud_msc_capacity_cb(0, &blocks, &size);
  assert(blocks == 2880 && size == 512);
  assert(tud_msc_test_unit_ready_cb(0) && !tud_msc_test_unit_ready_cb(1));
  assert(tud_msc_read10_cb(0, 0, 1, buf, 1) == 1 && buf[0] == 43);
  assert(tud_msc_read10_cb(0, 2879, 0, buf, 512) == 512);
  assert(tud_msc_read10_cb(0, 2879, 511, buf, 2) < 0 && asc == 0x21);
  assert(tud_msc_read10_cb(0, 2880, 0, buf, 1) < 0);
  assert(tud_msc_read10_cb(0, UINT32_MAX, 0, buf, 1) < 0);
  assert(tud_msc_read10_cb(0, 0, 512, buf, 1) < 0);
  assert(tud_msc_read10_cb(0, 0, 1, buf, UINT32_MAX) < 0);
  assert(tud_msc_read10_cb(1, 0, 0, buf, 1) < 0 && asc == 0x25);
  assert(!tud_msc_is_writable_cb(0));
  assert(tud_msc_write10_cb(0, 0, 0, buf, 512) < 0 && sense == 7 && asc == 0x27);
  assert(tud_msc_scsi_cb(0, buf, buf, 512) < 0 && sense == 5);
  assert(tud_msc_read10_cb(0, 0, 0, buf, 1) == 1 && buf[0] == 42);
}
