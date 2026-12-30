#include "tusb.h"
#include <string.h>

enum { BLOCK_SIZE = 512, BLOCK_COUNT = 2880 };
extern const uint8_t setup_image[BLOCK_COUNT * BLOCK_SIZE];

void tud_msc_inquiry_cb(uint8_t lun, uint8_t vendor[8], uint8_t product[16], uint8_t rev[4]) {
  (void)lun;
  memcpy(vendor, "PID     ", 8);
  memcpy(product, "PID-2350 Setup  ", 16);
  memcpy(rev, "1.00", 4);
}

bool tud_msc_test_unit_ready_cb(uint8_t lun) {
  return lun == 0;
}

void tud_msc_capacity_cb(uint8_t lun, uint32_t *count, uint16_t *size) {
  *count = lun == 0 ? BLOCK_COUNT : 0;
  *size = BLOCK_SIZE;
}

bool tud_msc_is_writable_cb(uint8_t lun) {
  (void)lun;
  return false;
}

int32_t tud_msc_read10_cb(uint8_t lun, uint32_t lba, uint32_t offset, void *buf, uint32_t len) {
  if (lun || lba >= BLOCK_COUNT || offset >= BLOCK_SIZE ||
      len > sizeof(setup_image) - lba * BLOCK_SIZE - offset) {
    tud_msc_set_sense(lun, SCSI_SENSE_ILLEGAL_REQUEST, lun ? 0x25 : 0x21, 0);
    return TUD_MSC_RET_ERROR;
  }
  memcpy(buf, setup_image + lba * BLOCK_SIZE + offset, len);
  return (int32_t)len;
}

int32_t tud_msc_write10_cb(uint8_t lun, uint32_t lba, uint32_t offset, uint8_t *buf, uint32_t len) {
  (void)lba;
  (void)offset;
  (void)buf;
  (void)len;
  tud_msc_set_sense(lun, SCSI_SENSE_DATA_PROTECT, 0x27, 0);
  return TUD_MSC_RET_ERROR;
}

int32_t tud_msc_scsi_cb(uint8_t lun, const uint8_t cmd[16], void *buf, uint16_t len) {
  (void)cmd;
  (void)buf;
  (void)len;
  tud_msc_set_sense(lun, SCSI_SENSE_ILLEGAL_REQUEST, 0x20, 0);
  return TUD_MSC_RET_ERROR;
}
