#pragma once

#include <cstdint>

#include "esp_err.h"

// Ett mätvärde som väntar på att skickas. `seq` är enhetens löpnummer och
// tillsammans med deviceId den unika nyckeln i hela kedjan (se KONTRAKT.md).
struct telemetry_sample_t {
    uint32_t seq;
    int64_t measured_at_unix;  // sekunder sedan 1970 (UTC), 0 = klockan var inte synkad
    int64_t uptime_us;         // esp_timer vid mätningen, används för att räkna ut tiden i efterhand
    float temperature_c;
    float pressure_hpa;
    float humidity_pct;
};

enum class ingest_result_t {
    Accepted,  // 2xx (eller 409): mottaget, ta bort ur kön
    Rejected,  // 4xx: servern vill aldrig ha just det här värdet, ta bort ur kön
    Retry,     // nätfel, timeout, 408/425/429/5xx: behåll i kön och försök igen med samma seq
};

// `url`, `device_key` och `device_id` måste leva så länge klienten används (statiska strängar).
esp_err_t ingest_init(const char *url, const char *device_key, const char *device_id);

// Skickar ett mätvärde som JSON med HTTPS POST. Enkeltrådad: anropa alltid från samma task.
ingest_result_t ingest_post(const telemetry_sample_t &sample);

// Stänger anslutningen (skapas på nytt vid nästa ingest_post).
void ingest_close(void);
