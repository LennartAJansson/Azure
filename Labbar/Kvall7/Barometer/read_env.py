import os
from SCons.Script import DefaultEnvironment

env = DefaultEnvironment()

# Nycklar som blir C-makron (strängar) i firmware, t.ex. INGEST_URL -> "https://..."
# WIFI_SSID_2/WIFI_PASS_2 är valfria (reservnät, t.ex. hemma och jobbet).
FIRMWARE_STRING_KEYS = (
    "WIFI_SSID",
    "WIFI_PASS",
    "WIFI_SSID_2",
    "WIFI_PASS_2",
    "INGEST_URL",
    "DEVICE_KEY",
)

# Läs .env från projektroten (inte aktuell arbetskatalog) om den finns
env_path = os.path.join(env.subst("$PROJECT_DIR"), ".env")
if os.path.exists(env_path):
    with open(env_path, encoding="utf-8-sig") as f:
        for line in f:
            line = line.strip()
            # Hoppa över tomma rader och kommentarer
            if not line or line.startswith("#") or "=" not in line:
                continue

            key, value = line.split("=", 1)
            key = key.strip()
            value = value.strip().strip('"').strip("'")

            # Sätt variabeln i operativsystemets miljö för denna process
            os.environ[key] = value

            # Sätt variabeln i PlatformIOs interna byggmiljö (sysenv)
            env["ENV"][key] = value
            if key in FIRMWARE_STRING_KEYS and value:
                env.Append(CPPDEFINES=[(key, '\\"' + value + '\\"')])
