/* C interface to PKHeX.Core. Implemented by core/PkhexBridge/Exports.cs. */
#ifndef PKHEX_BRIDGE_H
#define PKHEX_BRIDGE_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

/*
 * Runs one method, for example "save.open". json holds its arguments as an object; data is optional
 * binary input, which is copied and never modified. All text is UTF-8.
 *
 * Returns JSON, either {"ok": ...} or {"error": {"code": ..., "message": ...}}. Release it with pkx_free.
 */
char *pkx_call(const char *method, const char *json, const uint8_t *data, int32_t length);

/*
 * Collects binary output announced by a result as {"blob": id, "length": n}. Returns the length, or -1
 * if the blob is unknown or larger than capacity. A blob can be collected once.
 */
int32_t pkx_take_blob(int32_t blob, uint8_t *buffer, int32_t capacity);

void pkx_free(char *text);

#ifdef __cplusplus
}
#endif

#endif
