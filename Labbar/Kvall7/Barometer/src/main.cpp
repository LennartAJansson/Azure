#include <algorithm>
#include <atomic>
#include <cstddef>
#include <cstdint>
#include <cstdio>
#include <cstring>
#include <ctime>

#include "esp_event.h"
#include "esp_log.h"
#include "esp_mac.h"
#include "esp_netif.h"
#include "esp_sntp.h"
#include "esp_timer.h"
#include "esp_wifi.h"
#include "freertos/FreeRTOS.h"
#include "freertos/task.h"
#include "nvs_flash.h"

#include "bme280_handler.h"
#include "ingest_client.h"
#include "sequence.h"

// Hemligheter och adresser kommer från .env via read_env.py (se .env.example) – ligger inte i git
#if !defined(WIFI_SSID) || !defined(WIFI_PASS)
#error "WIFI_SSID/WIFI_PASS saknas. Skapa en .env i projektroten (se .env.example)."
#endif
#if !defined(INGEST_URL) || !defined(DEVICE_KEY)
#error "INGEST_URL/DEVICE_KEY saknas. Lägg till dem i .env (se .env.example)."
#endif
#if defined(WIFI_SSID_2) && defined(WIFI_PASS_2)
#define HAS_WIFI_2 1
#endif

// Fälten i wifi_config_t är fasta arrayer; fel längd ska fångas vid kompilering.
static_assert(sizeof(WIFI_SSID) - 1 <= sizeof(wifi_sta_config_t::ssid), "WIFI_SSID är för lång (max 32 tecken)");
static_assert(sizeof(WIFI_PASS) - 1 < sizeof(wifi_sta_config_t::password), "WIFI_PASS är för långt (max 63 tecken)");
#ifdef HAS_WIFI_2
static_assert(sizeof(WIFI_SSID_2) - 1 <= sizeof(wifi_sta_config_t::ssid), "WIFI_SSID_2 är för lång (max 32 tecken)");
static_assert(sizeof(WIFI_PASS_2) - 1 < sizeof(wifi_sta_config_t::password), "WIFI_PASS_2 är för långt (max 63 tecken)");
#endif

namespace {

constexpr const char *TAG = "MAIN";

// ---- Konfiguration ----------------------------------------------------------
constexpr TickType_t kSampleInterval = pdMS_TO_TICKS(10000);

// TLS-handskakningen är stackkrävande; 8 KB räckte för NATS men inte för HTTPS.
constexpr uint32_t kTelemetryStackBytes = 16384;
constexpr UBaseType_t kTelemetryPriority = 5;
constexpr BaseType_t kTelemetryCore = 1;

// WiFi: efter så här många misslyckade försök i rad provas nästa nätverk (om fler är konfigurerade).
constexpr uint32_t kAttemptsPerNetwork = 5;

// Klockan räknas som synkad när den visar något efter 2024-01-01 (utan SNTP startar ESP32 på 1970).
constexpr time_t kMinValidEpoch = 1704067200;
constexpr uint32_t kSntpWaitMs = 15000;
constexpr uint32_t kSntpPollMs = 500;
constexpr const char *kSntpServer = "pool.ntp.org";

// Kö för värden som inte har kunnat skickas (ingen WiFi, Azure onåbart). 360 värden = 1 timme.
// Värdena skickas om med samma seq, så en dubblett är ofarlig (idempotent mottagare).
constexpr size_t kQueueCapacity = 360;
constexpr size_t kMaxSendsPerCycle = 20;  // töm inte hela kön på en gång, mätningen ska inte stanna

constexpr size_t kDeviceIdSize = 24;  // "esp32-" + 12 hex + '\0'

struct wifi_network_t {
    const char *ssid;
    const char *pass;
};

constexpr wifi_network_t kNetworks[] = {
    {WIFI_SSID, WIFI_PASS},
#ifdef HAS_WIFI_2
    {WIFI_SSID_2, WIFI_PASS_2},
#endif
};
constexpr size_t kNetworkCount = sizeof(kNetworks) / sizeof(kNetworks[0]);

// ---- Delat tillstånd (skrivs av event-tasken, läses av telemetry-tasken) ----
std::atomic<bool> s_wifi_connected{false};
size_t s_network_index = 0;      // bara event-tasken
uint32_t s_failed_attempts = 0;  // bara event-tasken

char s_device_id[kDeviceIdSize] = "";

// ---- Kö (bara telemetry-tasken) ---------------------------------------------
telemetry_sample_t s_queue[kQueueCapacity];
size_t s_queue_head = 0;
size_t s_queue_count = 0;
bool s_clock_sync_started = false;

void apply_network(size_t index) {
    wifi_config_t config = {};
    const size_t ssid_len = std::min(std::strlen(kNetworks[index].ssid), sizeof(config.sta.ssid));
    const size_t pass_len = std::min(std::strlen(kNetworks[index].pass), sizeof(config.sta.password) - 1);
    std::memcpy(config.sta.ssid, kNetworks[index].ssid, ssid_len);
    std::memcpy(config.sta.password, kNetworks[index].pass, pass_len);
    ESP_ERROR_CHECK(esp_wifi_set_config(WIFI_IF_STA, &config));
}

void wifi_event_handler(void * /*arg*/, esp_event_base_t event_base, int32_t event_id, void *event_data) {
    if (event_base == WIFI_EVENT && event_id == WIFI_EVENT_STA_START) {
        esp_wifi_connect();
    } else if (event_base == WIFI_EVENT && event_id == WIFI_EVENT_STA_DISCONNECTED) {
        s_wifi_connected = false;
        ++s_failed_attempts;
        const auto *disconnected = static_cast<const wifi_event_sta_disconnected_t *>(event_data);
        ESP_LOGW(TAG, "WiFi-nätverk %u av %u bortkopplat: orsak %u, försök %u",
                 static_cast<unsigned>(s_network_index + 1), static_cast<unsigned>(kNetworkCount),
                 static_cast<unsigned>(disconnected->reason), static_cast<unsigned>(s_failed_attempts));
        if (kNetworkCount > 1 && s_failed_attempts >= kAttemptsPerNetwork) {
            s_failed_attempts = 0;
            s_network_index = (s_network_index + 1) % kNetworkCount;
            ESP_LOGW(TAG, "Provar WiFi-nätverk %u av %u", static_cast<unsigned>(s_network_index + 1),
                     static_cast<unsigned>(kNetworkCount));
            apply_network(s_network_index);
        }
        const esp_err_t err = esp_wifi_connect();
        if (err != ESP_OK) {
            ESP_LOGE(TAG, "Kunde inte starta WiFi-anslutning: %s", esp_err_to_name(err));
        }
    } else if (event_base == IP_EVENT && event_id == IP_EVENT_STA_GOT_IP) {
        s_failed_attempts = 0;
        s_wifi_connected = true;
        ESP_LOGI(TAG, "WiFi anslutet! IP-adress erhållen.");
    }
}

void wifi_init() {
    ESP_ERROR_CHECK(esp_netif_init());
    ESP_ERROR_CHECK(esp_event_loop_create_default());
    esp_netif_create_default_wifi_sta();

    const wifi_init_config_t init_cfg = WIFI_INIT_CONFIG_DEFAULT();
    ESP_ERROR_CHECK(esp_wifi_init(&init_cfg));

    ESP_ERROR_CHECK(esp_event_handler_instance_register(WIFI_EVENT, ESP_EVENT_ANY_ID, &wifi_event_handler, nullptr, nullptr));
    ESP_ERROR_CHECK(esp_event_handler_instance_register(IP_EVENT, IP_EVENT_STA_GOT_IP, &wifi_event_handler, nullptr, nullptr));

    ESP_ERROR_CHECK(esp_wifi_set_mode(WIFI_MODE_STA));
    apply_network(s_network_index);
    ESP_ERROR_CHECK(esp_wifi_start());
}

// deviceId = "esp32-" + MAC (utan kolon). Till skillnad från IP-adressen ändras den aldrig,
// så den duger som identitet i databasen. Står även i seriemonitorn vid start.
void make_device_id(char *out, size_t out_size) {
    uint8_t mac[6] = {};
    if (esp_read_mac(mac, ESP_MAC_WIFI_STA) != ESP_OK) {
        ESP_LOGW(TAG, "Kunde inte läsa MAC-adress");
    }
    std::snprintf(out, out_size, "esp32-%02X%02X%02X%02X%02X%02X", mac[0], mac[1], mac[2], mac[3], mac[4], mac[5]);
}

bool clock_is_valid() {
    return std::time(nullptr) >= kMinValidEpoch;
}

// Startar SNTP första gången WiFi är uppe och väntar en stund på första synkningen.
// Om nätverket stänger UDP 123 uteblir synkningen. Värdena skickas då utan measuredAt
// och servern stämplar dem i stället (receivedAt).
void start_clock_sync_once() {
    if (s_clock_sync_started) {
        return;
    }
    s_clock_sync_started = true;

    esp_sntp_setoperatingmode(ESP_SNTP_OPMODE_POLL);
    esp_sntp_setservername(0, kSntpServer);
    esp_sntp_init();

    for (uint32_t waited = 0; !clock_is_valid() && waited < kSntpWaitMs; waited += kSntpPollMs) {
        vTaskDelay(pdMS_TO_TICKS(kSntpPollMs));
    }
    if (clock_is_valid()) {
        ESP_LOGI(TAG, "Klockan synkad via SNTP");
    } else {
        ESP_LOGW(TAG, "Ingen SNTP-synk ännu – skickar utan measuredAt tills klockan är rätt");
    }
}

void queue_push(const telemetry_sample_t &sample) {
    if (s_queue_count == kQueueCapacity) {
        s_queue_head = (s_queue_head + 1) % kQueueCapacity;  // släng äldsta
        --s_queue_count;
        ESP_LOGW(TAG, "Kön är full – äldsta värdet kastades");
    }
    s_queue[(s_queue_head + s_queue_count) % kQueueCapacity] = sample;
    ++s_queue_count;
}

// Värden som mättes innan klockan var synkad får sin riktiga tid i efterhand:
// nuvarande tid minus hur länge sedan mätningen gjordes (enligt esp_timer).
void fix_missing_timestamp(telemetry_sample_t &sample) {
    if (sample.measured_at_unix != 0 || !clock_is_valid()) {
        return;
    }
    const int64_t age_s = (esp_timer_get_time() - sample.uptime_us) / 1000000;
    sample.measured_at_unix = static_cast<int64_t>(std::time(nullptr)) - age_s;
}

// Skickar äldsta värdet först. Vid fel ligger värdet kvar och skickas om med samma seq.
void flush_queue() {
    for (size_t sent = 0; s_queue_count > 0 && sent < kMaxSendsPerCycle; ++sent) {
        fix_missing_timestamp(s_queue[s_queue_head]);
        const ingest_result_t result = ingest_post(s_queue[s_queue_head]);
        if (result == ingest_result_t::Retry) {
            return;
        }
        s_queue_head = (s_queue_head + 1) % kQueueCapacity;
        --s_queue_count;
    }
}

void telemetry_task(void * /*pvParameters*/) {
    ESP_LOGI(TAG, "Telemetry-task startad. deviceId=%s", s_device_id);

    TickType_t last_wake = xTaskGetTickCount();
    while (true) {
        if (s_wifi_connected && !s_clock_sync_started) {
            start_clock_sync_once();
            last_wake = xTaskGetTickCount();  // SNTP-väntan ska inte ge en räcka av "försenade" cykler
        }

        bme280_measurement_t measurement = {};
        const esp_err_t err = bme280_read_data(&measurement);
        if (err != ESP_OK) {
            ESP_LOGW(TAG, "Kunde inte läsa BME280: %s", esp_err_to_name(err));
        } else {
            telemetry_sample_t sample = {};
            sample.seq = sequence_next();
            sample.measured_at_unix = clock_is_valid() ? static_cast<int64_t>(std::time(nullptr)) : 0;
            sample.uptime_us = esp_timer_get_time();
            sample.temperature_c = measurement.temperature_c;
            sample.pressure_hpa = measurement.pressure_hpa;
            sample.humidity_pct = measurement.humidity_pct;
            queue_push(sample);
        }

        if (s_wifi_connected) {
            flush_queue();
        }
        if (s_queue_count > 0) {
            ESP_LOGI(TAG, "%u värden väntar på att skickas", static_cast<unsigned>(s_queue_count));
        }

        vTaskDelayUntil(&last_wake, kSampleInterval);
    }
}

}  // namespace

extern "C" void app_main(void) {
    esp_err_t ret = nvs_flash_init();
    if (ret == ESP_ERR_NVS_NO_FREE_PAGES || ret == ESP_ERR_NVS_NEW_VERSION_FOUND) {
        ESP_ERROR_CHECK(nvs_flash_erase());
        ret = nvs_flash_init();
    }
    ESP_ERROR_CHECK(ret);

    ESP_ERROR_CHECK(sequence_init());
    make_device_id(s_device_id, sizeof(s_device_id));
    ESP_ERROR_CHECK(ingest_init(INGEST_URL, DEVICE_KEY, s_device_id));

    wifi_init();

    const esp_err_t sensor_err = bme280_init();
    if (sensor_err != ESP_OK) {
        ESP_LOGE(TAG, "Hårdvarufel: kunde inte initiera BME280: %s", esp_err_to_name(sensor_err));
        return;
    }

    const BaseType_t created = xTaskCreatePinnedToCore(telemetry_task, "telemetry_io", kTelemetryStackBytes,
                                                       nullptr, kTelemetryPriority, nullptr, kTelemetryCore);
    if (created != pdPASS) {
        ESP_LOGE(TAG, "Kunde inte skapa telemetry-task");
        return;
    }

    ESP_LOGI(TAG, "app_main slutförd.");
}
