cmake_minimum_required(VERSION 3.18)
project(vosk-bridge LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")

# --- Capture backend selection ---

# Picks which capture backend is compiled and which header audio_capture.h
# forwards to. The default keeps the shipped Android build unchanged.
# NOTE: aaudio is unmaintained legacy (broken on Quest — see KNOWN_LIMITATIONS).
set(VOSK_BRIDGE_CAPTURE "audiorecord" CACHE STRING "Capture backend: audiorecord|aaudio|stub")
set_property(CACHE VOSK_BRIDGE_CAPTURE PROPERTY STRINGS audiorecord aaudio stub)
if(NOT VOSK_BRIDGE_CAPTURE MATCHES "^(audiorecord|aaudio|stub)$")
    message(FATAL_ERROR "VOSK_BRIDGE_CAPTURE must be audiorecord, aaudio, or stub (got '${VOSK_BRIDGE_CAPTURE}')")
endif()
string(TOUPPER "${VOSK_BRIDGE_CAPTURE}" VOSK_BRIDGE_CAPTURE_UPPER)

# --- Source files ---

set(BRIDGE_SOURCES
    src/vosk_bridge.cpp
    src/audio_capture_${VOSK_BRIDGE_CAPTURE}.cpp
)

set(BRIDGE_HEADERS
    src/vosk_bridge.h
    src/ring_buffer.h
    src/tap.h
    src/result_queue.h
    src/audio_capture.h
    src/audio_capture_${VOSK_BRIDGE_CAPTURE}.h
    include/vosk_api.h
)

# --- Shared library ---

if(MSVC)
    add_compile_options(/utf-8)
endif()
if(ANDROID)
    add_compile_options(-ffile-prefix-map=${CMAKE_SOURCE_DIR}=voxr-src -ffile-prefix-map=${CMAKE_BINARY_DIR}=voxr-build)
endif()
if(WIN32)
    set(CMAKE_RUNTIME_OUTPUT_DIRECTORY "$<1:${CMAKE_BINARY_DIR}/bin>")
endif()

include(${CMAKE_CURRENT_SOURCE_DIR}/cmake/webrtc_agc2.cmake)

add_library(voxr-frontend-core STATIC
    src/frontend/decimator.cpp
    src/frontend/decimator.h
    src/frontend/decimator_taps.h
    src/frontend/front_end.cpp
    src/frontend/front_end.h
)
target_include_directories(voxr-frontend-core PUBLIC
    ${CMAKE_CURRENT_SOURCE_DIR}/src/frontend
)
target_link_libraries(voxr-frontend-core PRIVATE
    webrtc_agc2
)
set_target_properties(voxr-frontend-core PROPERTIES
    POSITION_INDEPENDENT_CODE ON
    C_VISIBILITY_PRESET hidden
    CXX_VISIBILITY_PRESET hidden
    VISIBILITY_INLINES_HIDDEN ON
)
if(CMAKE_CXX_COMPILER_ID MATCHES "Clang")
    target_compile_options(voxr-frontend-core PRIVATE -ffp-contract=off)
endif()

if(MSVC)
    add_library(voxr-frontend SHARED
        src/frontend/voxr_frontend.cpp
        src/frontend/voxr_frontend.h
    )
    target_link_libraries(voxr-frontend PRIVATE
        voxr-frontend-core
    )
endif()

add_library(vosk-bridge SHARED ${BRIDGE_SOURCES} ${BRIDGE_HEADERS})

target_compile_definitions(vosk-bridge PRIVATE VOSK_BRIDGE_CAPTURE_${VOSK_BRIDGE_CAPTURE_UPPER})

target_include_directories(vosk-bridge PRIVATE
    ${CMAKE_CURRENT_SOURCE_DIR}/src
    ${CMAKE_CURRENT_SOURCE_DIR}/include
)

# --- Link dependencies ---

# libvosk — prebuilt VOSK library (libvosk.so on Android; libvosk.lib + libvosk.dll on Windows).
# Set VOSK_LIB_DIR to the directory containing it for the target platform.
# Default: look next to the output in the Plugins directory.
if(NOT DEFINED VOSK_LIB_DIR)
    set(VOSK_LIB_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../Runtime/Plugins/Android/${ANDROID_ABI}")
endif()

if(WIN32)
    foreach(_vosk_file IN ITEMS libvosk.lib libvosk.dll libstdc++-6.dll libgcc_s_seh-1.dll libwinpthread-1.dll)
        if(NOT EXISTS "${VOSK_LIB_DIR}/${_vosk_file}")
            message(FATAL_ERROR "Missing ${VOSK_LIB_DIR}/${_vosk_file} - provision NativeBridge~/vendor per harness/README.md")
        endif()
    endforeach()
    file(COPY
        "${VOSK_LIB_DIR}/libvosk.dll"
        "${VOSK_LIB_DIR}/libstdc++-6.dll"
        "${VOSK_LIB_DIR}/libgcc_s_seh-1.dll"
        "${VOSK_LIB_DIR}/libwinpthread-1.dll"
        DESTINATION "${CMAKE_BINARY_DIR}/bin")
    add_library(vosk SHARED IMPORTED)
    set_target_properties(vosk PROPERTIES
        IMPORTED_IMPLIB "${VOSK_LIB_DIR}/libvosk.lib"
        IMPORTED_LOCATION "${VOSK_LIB_DIR}/libvosk.dll"
    )
else()
    add_library(vosk SHARED IMPORTED)
    set_target_properties(vosk PROPERTIES
        IMPORTED_LOCATION "${VOSK_LIB_DIR}/libvosk.so"
    )
endif()

target_link_libraries(vosk-bridge PRIVATE
    vosk
    voxr-frontend-core
)

if(ANDROID)
    target_link_libraries(vosk-bridge PRIVATE log)
endif()

# Hide internal symbols; only extern "C" exports remain visible.
set_target_properties(vosk-bridge PROPERTIES
    C_VISIBILITY_PRESET hidden
    CXX_VISIBILITY_PRESET hidden
)
if(NOT MSVC)
    set_target_properties(vosk-bridge PROPERTIES LINK_FLAGS "-Wl,--no-undefined -Wl,--strip-all -Wl,--exclude-libs,ALL")
endif()

# LTO via -flto=thin (NDK uses lld, not gold, so CMake's IPO property won't
# work). clang/lld-specific — Android only.
if(ANDROID)
    target_compile_options(vosk-bridge PRIVATE $<$<CONFIG:Release>:-flto=thin>)
    target_link_options(vosk-bridge PRIVATE $<$<CONFIG:Release>:-flto=thin>)
endif()

# --- Desktop harness (Tier C) ---

option(VOSK_BRIDGE_BUILD_HARNESS "Build the WAV->transcript harness CLI (desktop preset)" OFF)
if(VOSK_BRIDGE_BUILD_HARNESS)
    target_compile_definitions(vosk-bridge PUBLIC VOSK_BRIDGE_TEST_SEAMS)
    add_subdirectory(harness)
endif()
