#include "ingest_client.h"

#include <cmath>
#include <cstddef>
#include <cstdio>
#include <cstring>
#include <ctime>

#include "esp_crt_bundle.h"
#include "esp_http_client.h"
#include "esp_log.h"

namespace {

constexpr const char *TAG = "INGEST";

constexpr int kTimeoutMs = 10000;
constexpr size_t kBodySize = 320;
constexpr size_t kIsoTimeSize = 24;  // "2026-11-26T12:34:56Z" + '\0'

const char *s_url = nullptr;
const char *s_device_key = nullptr;
const char *s_device_id = nullptr;
esp_http_client_handle_t s_client = nullptr;

esp_http_client_handle_t get_client() {
    if (s_client != nullptr) {
        return s_client;
    }

    esp_http_client_config_t config = {};
    config.url = s_url;
    config.method = HTTP_METHOD_POST;
    config.timeout_ms = kTimeoutMs;
    config.crt_bundle_attach = esp_crt_bundle_attach;  // Mozillas rotcertifikat, räcker för *.azurewebsites.net
    config.keep_alive_enable = true;

    s_client = esp_http_client_init(&config);
    if (s_client == nullptr) {
        ESP_LOGE(TAG, "Kunde inte skapa HTTP-klient");
        return nullptr;
    }
    esp_http_client_set_header(s_client, "Content-Type", "application/json");
    esp_http_client_set_header(s_client, "x-device-key", s_device_key);
    return s_client;
}

// Bygger JSON enligt KONTRAKT.md. Utelämnar measuredAt när klockan inte är synkad,
// då stämplar servern själv tiden (receivedAt).
bool build_body(char *out, size_t out_size, const telemetry_sample_t &s) {
    if (!std::isfinite(s.temperature_c) || !std::isfinite(s.pressure_hpa) || !std::isfinite(s.humidity_pct)) {
        return false;  // NaN/inf blir ogiltig JSON
    }

    char measured_at[64] = "";
    if (s.measured_at_unix > 0) {
        const time_t t = static_cast<time_t>(s.measured_at_unix);
        tm utc = {};
        gmtime_r(&t, &utc);
        char iso[kIsoTimeSize];
        if (std::strftime(iso, sizeof(iso), "%Y-%m-%dT%H:%M:%SZ", &utc) == 0) {
            return false;
        }
        std::snprintf(measured_at, sizeof(measured_at), "\"measuredAt\":\"%s\",", iso);
    }

    const int n = std::snprintf(out, out_size,
                                "{\"schemaVersion\":1,\"deviceId\":\"%s\",\"seq\":%lu,%s"
                                "\"temperatureC\":%.2f,\"pressureHpa\":%.2f,\"humidityPct\":%.2f}",
                                s_device_id, static_cast<unsigned long>(s.seq), measured_at,
                                static_cast<double>(s.temperature_c), static_cast<double>(s.pressure_hpa),
                                static_cast<double>(s.humidity_pct));
    return n > 0 && static_cast<size_t>(n) < out_size;
}

ingest_result_t classify(int status) {
    if ((status >= 200 && status < 300) || status == 409) {
        return ingest_result_t::Accepted;  // 409: servern har redan det här värdet
    }
    if (status == 408 || status == 425 || status == 429 || status >= 500) {
        return ingest_result_t::Retry;
    }
    return ingest_result_t::Rejected;
}

}  // namespace

esp_err_t ingest_init(const char *url, const char *device_key, const char *device_id) {
    if (url == nullptr || device_key == nullptr || device_id == nullptr) {
        return ESP_ERR_INVALID_ARG;
    }
    s_url = url;
    s_device_key = device_key;
    s_device_id = device_id;
    return ESP_OK;
}

ingest_result_t ingest_post(const telemetry_sample_t &sample) {
    if (s_url == nullptr) {
        ESP_LOGE(TAG, "ingest_init har inte anropats");
        return ingest_result_t::Retry;
    }

    char body[kBodySize];
    if (!build_body(body, sizeof(body), sample)) {
        ESP_LOGE(TAG, "seq %lu: kunde inte bygga JSON, värdet kastas", static_cast<unsigned long>(sample.seq));
        return ingest_result_t::Rejected;
    }

    esp_http_client_handle_t client = get_client();
    if (client == nullptr) {
        return ingest_result_t::Retry;
    }

    esp_http_client_set_post_field(client, body, static_cast<int>(std::strlen(body)));
    const esp_err_t err = esp_http_client_perform(client);
    if (err != ESP_OK) {
        ESP_LOGW(TAG, "seq %lu: POST misslyckades (%s), försöker igen senare", static_cast<unsigned long>(sample.seq),
                 esp_err_to_name(err));
        ingest_close();  // ny anslutning vid nästa försök
        return ingest_result_t::Retry;
    }

    const int status = esp_http_client_get_status_code(client);
    const ingest_result_t result = classify(status);
    switch (result) {
        case ingest_result_t::Accepted:
            ESP_LOGI(TAG, "seq %lu: HTTP %d", static_cast<unsigned long>(sample.seq), status);
            break;
        case ingest_result_t::Rejected:
            // 401/403 betyder oftast fel DEVICE_KEY. Värdet kastas, men felet ska synas tydligt.
            ESP_LOGE(TAG, "seq %lu: avvisades med HTTP %d%s", static_cast<unsigned long>(sample.seq), status,
                     (status == 401 || status == 403) ? " (kontrollera DEVICE_KEY)" : "");
            break;
        case ingest_result_t::Retry:
            ESP_LOGW(TAG, "seq %lu: HTTP %d, försöker igen senare", static_cast<unsigned long>(sample.seq), status);
            break;
    }
    return result;
}

void ingest_close(void) {
    if (s_client != nullptr) {
        esp_http_client_cleanup(s_client);
        s_client = nullptr;
    }
}
