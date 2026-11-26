import csv

from SCons.Script import DefaultEnvironment

env = DefaultEnvironment()

# ESP-IDF resets OTA data on upload, so the bootloader selects the factory app.
with open(env.subst("$PARTITIONS_TABLE_CSV"), encoding="utf-8-sig", newline="") as file:
    partitions = [
        [field.strip() for field in row]
        for row in csv.reader(file)
        if row and not row[0].lstrip().startswith("#")
    ]

factory = [row for row in partitions if len(row) >= 4 and row[1:3] == ["app", "factory"]]
if len(factory) != 1 or not factory[0][3]:
    raise ValueError("Partition table must contain one factory app with an explicit offset")

offset = factory[0][3]
env.Replace(ESP32_APP_OFFSET=offset)
env["INTEGRATION_EXTRA_DATA"]["application_offset"] = offset


def use_factory_offset(target, source, env):
    env.Replace(ESP32_APP_OFFSET=offset)
    env["INTEGRATION_EXTRA_DATA"]["application_offset"] = offset


for target in ("upload", "erase_upload", "$BUILD_DIR/${PROGNAME}.bin"):
    env.AddPreAction(target, use_factory_offset)
