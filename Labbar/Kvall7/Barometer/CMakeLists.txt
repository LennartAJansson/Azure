cmake_minimum_required(VERSION 3.16.0)
# Limit the linker fragment list to used components and PlatformIO's build environment.
set(COMPONENTS src __pio_env)
include($ENV{IDF_PATH}/tools/cmake/project.cmake)
project(Barometer)
