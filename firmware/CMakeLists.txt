cmake_minimum_required(VERSION 3.20)
include(${PICO_SDK_PATH}/external/pico_sdk_import.cmake)
project(usb_printer C CXX ASM)
pico_sdk_init()

add_executable(usb_printer main.c usb_descriptors.c)
set(PID_SETUP_DIR "" CACHE PATH "Optional folder containing Windows.exe and README.txt")
if(NOT PID_SETUP_DIR STREQUAL "")
    find_package(Python3 REQUIRED COMPONENTS Interpreter)
    add_custom_command(OUTPUT setup.img
        COMMAND Python3::Interpreter "${CMAKE_CURRENT_SOURCE_DIR}/setup_drive.py"
                "${PID_SETUP_DIR}" "${CMAKE_CURRENT_BINARY_DIR}/setup.img"
        DEPENDS setup_drive.py "${PID_SETUP_DIR}/Windows.exe" "${PID_SETUP_DIR}/README.txt"
        VERBATIM)
    set_source_files_properties(setup_image.S PROPERTIES
        OBJECT_DEPENDS "${CMAKE_CURRENT_BINARY_DIR}/setup.img")
    target_sources(usb_printer PRIVATE setup_image.S setup_msc.c)
    target_compile_definitions(usb_printer PRIVATE PID_SETUP_MSC=1)
endif()
target_include_directories(usb_printer PRIVATE ${CMAKE_CURRENT_LIST_DIR})
target_link_libraries(usb_printer PRIVATE pico_stdlib tinyusb_device tinyusb_board)
get_filename_component(workspace "${CMAKE_CURRENT_LIST_DIR}/.." ABSOLUTE)
target_compile_options(usb_printer PRIVATE "-ffile-prefix-map=${workspace}=.")
pico_add_extra_outputs(usb_printer)
