#pragma once

#include <cstdint>

#include "esp_err.h"

// Löpnummer som aldrig återanvänds, inte ens efter omstart eller strömavbrott.
// Därför går (deviceId, seq) att använda som unik nyckel i databasen.
//
// Metoden: NVS lagrar en övre gräns. Vid start börjar räknaren på den sparade gränsen
// (högre än allt som delats ut tidigare) och en ny gräns 100 steg högre sparas.
// Det kostar en flash-skrivning per 100 värden i stället för en per värde.
// Följden är att löpnumren kan ha luckor efter en omstart, så luckor betyder inte förlorad data.
//
// Kräver att nvs_flash_init() redan har körts.
esp_err_t sequence_init(void);

// Nästa löpnummer (börjar på 1). Anropas från en enda task.
uint32_t sequence_next(void);
