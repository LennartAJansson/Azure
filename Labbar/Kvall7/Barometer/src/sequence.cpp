#include "sequence.h"

#include "esp_check.h"
#include "esp_log.h"
#include "nvs.h"

namespace {

constexpr const char *TAG = "SEQ";
constexpr const char *kNamespace = "telemetry";
constexpr const char *kLimitKey = "seq_limit";
constexpr uint32_t kBlockSize = 100;

nvs_handle_t s_handle = 0;
uint32_t s_next = 1;
uint32_t s_limit = 0;

esp_err_t persist_limit(uint32_t limit) {
    ESP_RETURN_ON_ERROR(nvs_set_u32(s_handle, kLimitKey, limit), TAG, "skriv seq_limit");
    return nvs_commit(s_handle);
}

}  // namespace

esp_err_t sequence_init(void) {
    ESP_RETURN_ON_ERROR(nvs_open(kNamespace, NVS_READWRITE, &s_handle), TAG, "öppna NVS");

    uint32_t stored = 0;
    const esp_err_t err = nvs_get_u32(s_handle, kLimitKey, &stored);
    if (err != ESP_OK && err != ESP_ERR_NVS_NOT_FOUND) {
        return err;
    }

    s_next = (stored == 0) ? 1 : stored;
    s_limit = s_next + kBlockSize;
    ESP_RETURN_ON_ERROR(persist_limit(s_limit), TAG, "spara ny gräns");

    ESP_LOGI(TAG, "Löpnummer startar på %lu (gräns %lu)", static_cast<unsigned long>(s_next),
             static_cast<unsigned long>(s_limit));
    return ESP_OK;
}

uint32_t sequence_next(void) {
    if (s_next >= s_limit) {
        s_limit += kBlockSize;
        if (persist_limit(s_limit) != ESP_OK) {
            // Löpnummer kan återanvändas efter nästa omstart om det här fallerar.
            ESP_LOGE(TAG, "Kunde inte spara ny gräns för löpnummer");
        }
    }
    return s_next++;
}
