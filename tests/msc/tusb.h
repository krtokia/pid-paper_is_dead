#pragma once
#include <stdint.h>
#include <stdbool.h>

enum { TUD_MSC_RET_ERROR = -1, SCSI_SENSE_ILLEGAL_REQUEST = 5, SCSI_SENSE_DATA_PROTECT = 7 };
static uint8_t sense, asc;
static bool tud_msc_set_sense(uint8_t lun, uint8_t key, uint8_t code, uint8_t qualifier) {
  sense = key;
  asc = code;
  return true;
}
