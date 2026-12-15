#include <cmath>
#include <cstring>
#include <filesystem>
#include <fstream>
#include <limits>
#include <string>
#include <vector>

#include <doctest/doctest.h>

#include "hoverhere/params/params.hpp"
#include "hoverhere/sim_api.h"

// The parameter set functions of the C API: the same calls a language binding makes (blob in, blob out).

using namespace hoverhere::params;

namespace {

constexpr uint32_t kSize = static_cast<uint32_t>(sizeof(ModelParams));

bool same_values(const ModelParams& a, const ModelParams& b, const bool include_calculated = true)
{
    for (const ParamDescriptor& d : model_param_descriptors()) {
        if (d.calculated && !include_calculated) {
            continue;
        }
        const std::size_t count = value_count(&a, d);
        if (count != value_count(&b, d)) {
            return false;
        }
        for (std::size_t i = 0; i < count; ++i) {
            if (read_component(&a, d, i) != read_component(&b, d, i)) {
                return false;
            }
        }
    }
    return true;
}

ModelParams defaults_from_api()
{
    ModelParams p;
    REQUIRE(hh_params_init_defaults(&p, kSize) == HH_OK);
    return p;
}

std::string load(ModelParams& p, const std::string& xml, const int32_t kind, hh_result* result = nullptr)
{
    char message[2048];
    int32_t length = -1;
    const hh_result r = hh_params_load_xml_text(&p, kSize, xml.c_str(), "test.xml", kind, message, sizeof message, &length);
    if (result != nullptr) {
        *result = r;
    }
    return std::string(message);
}

std::string to_xml(const ModelParams& p, const int32_t kind, const char* base = nullptr, const uint32_t flags = 0, hh_result* result = nullptr)
{
    std::vector<char> buffer(64 * 1024);
    int32_t length = -1;
    hh_result r = hh_params_to_xml_text(&p, kSize, kind, base, flags, buffer.data(), static_cast<int32_t>(buffer.size()), &length);
    if (r == HH_ERROR_BUFFER_TOO_SMALL) {
        buffer.resize(static_cast<std::size_t>(length) + 1);
        r = hh_params_to_xml_text(&p, kSize, kind, base, flags, buffer.data(), static_cast<int32_t>(buffer.size()), &length);
    }
    if (result != nullptr) {
        *result = r;
    }
    if (r == HH_OK) {
        CHECK(static_cast<std::size_t>(length) == std::strlen(buffer.data()));
    }
    return std::string(buffer.data());
}

// The raw block of a foreign caller can hold any bytes: these helpers write them behind the typed view.
unsigned char* raw_field(ModelParams& p, const char* path)
{
    const ParamDescriptor* d = find_descriptor(model_param_descriptors(), path);
    REQUIRE(d != nullptr);
    return reinterpret_cast<unsigned char*>(&p) + d->offset;
}

void poke_int(ModelParams& p, const char* path, const std::int32_t value)
{
    std::memcpy(raw_field(p, path), &value, sizeof value);
}

std::int32_t peek_int(ModelParams& p, const char* path)
{
    std::int32_t value = 0;
    std::memcpy(&value, raw_field(p, path), sizeof value);
    return value;
}

constexpr const char* kHeliXml = R"(<?xml version="1.0"?>
<stru_transmitter_and_helicopter>
  <helicopter>
    <mass_total><val>3.9</val></mass_total>
    <accumulator><cell_count><val>12</val></cell_count></accumulator>
    <governor><target_rpm><vect3><x>1500</x><y>1900</y><z>2300</z></vect3></target_rpm></governor>
  </helicopter>
</stru_transmitter_and_helicopter>)";

}  // namespace

TEST_CASE("params api: size and schema fingerprint identify the generated struct")
{
    CHECK(hh_params_struct_size() == sizeof(ModelParams));
    CHECK(std::string(hh_params_schema_fingerprint()) == std::string(kSchemaFingerprint));
    CHECK(HH_ABI_VERSION == 3u);
}

TEST_CASE("params api: defaults come with calculated parameters, wrong sizes and null pointers are refused")
{
    const ModelParams p = defaults_from_api();
    ModelParams expected = make_default_params();
    update_calculated(expected);
    CHECK(same_values(p, expected));
    CHECK(p.helicopter.accumulator.voltage == doctest::Approx(p.helicopter.accumulator.voltage_per_cell * p.helicopter.accumulator.cell_count));
    CHECK(p.helicopter.accumulator.voltage > 0);

    ModelParams scratch;
    CHECK(hh_params_init_defaults(&scratch, kSize - 8) == HH_ERROR_INVALID_ARGUMENT);
    CHECK(hh_params_init_defaults(&scratch, kSize + 8) == HH_ERROR_INVALID_ARGUMENT);
    CHECK(hh_params_init_defaults(nullptr, kSize) == HH_ERROR_INVALID_ARGUMENT);
    CHECK(hh_params_update_calculated(nullptr, kSize) == HH_ERROR_INVALID_ARGUMENT);
    CHECK(hh_params_validate(&scratch, 1, nullptr, 0, nullptr) == HH_ERROR_INVALID_ARGUMENT);
    CHECK(hh_params_load_xml_text(&scratch, kSize, nullptr, "x", HH_XML_AUTO, nullptr, 0, nullptr) == HH_ERROR_INVALID_ARGUMENT);
}

TEST_CASE("params api: an unaligned block works the same as an aligned one")
{
    std::vector<unsigned char> raw(kSize + 1);
    REQUIRE(hh_params_init_defaults(raw.data() + 1, kSize) == HH_OK);
    ModelParams copy;
    std::memcpy(static_cast<void*>(&copy), raw.data() + 1, kSize);
    CHECK(same_values(copy, defaults_from_api()));
}

TEST_CASE("params api: a loaded file is an overlay and refreshes the calculated parameters")
{
    ModelParams p = defaults_from_api();
    const ModelParams before = p;
    hh_result result = HH_ERROR_INTERNAL;
    const std::string message = load(p, kHeliXml, HH_XML_AUTO, &result);
    INFO(message);
    CHECK(result == HH_OK);
    CHECK(message.empty());
    CHECK(p.helicopter.mass_total == 3.9);
    CHECK(p.helicopter.accumulator.cell_count == 12);
    CHECK(p.helicopter.governor.target_rpm[1] == 1900);
    CHECK(p.helicopter.mainrotor.R == before.helicopter.mainrotor.R);
    CHECK(p.helicopter.accumulator.voltage == doctest::Approx(12 * p.helicopter.accumulator.voltage_per_cell));  // calculated
    CHECK(p.helicopter.governor.saturation_max == p.helicopter.accumulator.voltage);

    // explicit kinds, warnings for out of range values do not fail the call
    ModelParams q = defaults_from_api();
    const std::string warning = load(q, "<stru_scenery><gravity><val>99</val></gravity></stru_scenery>", HH_XML_SCENERY, &result);
    CHECK(result == HH_OK);
    CHECK(q.scenery.gravity == 99);
    CHECK(warning.find("gravity") != std::string::npos);
}

TEST_CASE("params api: a failed load leaves the parameters unchanged")
{
    ModelParams p = defaults_from_api();
    const ModelParams before = p;
    hh_result result = HH_OK;

    load(p, "<stru_transmitter_and_helicopter><helicopter><mass_total><val>oops</val></mass_total></helicopter>", HH_XML_AUTO, &result);
    CHECK(result == HH_ERROR_PARSE);
    CHECK(same_values(p, before));

    load(p, "<unknown_root/>", HH_XML_AUTO, &result);
    CHECK(result == HH_ERROR_PARSE);

    load(p, "<stru_transmitter_and_helicopter><helicopter><mass_total><val>oops</val></mass_total></helicopter></stru_transmitter_and_helicopter>",
         HH_XML_HELICOPTER, &result);
    CHECK(result == HH_ERROR_PARSE);
    CHECK(same_values(p, before));

    load(p, kHeliXml, HH_XML_MAINROTOR_MECHANICS, &result);
    CHECK(result == HH_ERROR_INVALID_ARGUMENT);
    CHECK(same_values(p, before));
}

TEST_CASE("params api: written XML reads back, with a base document and as a reduced overlay")
{
    ModelParams p = defaults_from_api();
    load(p, kHeliXml, HH_XML_AUTO);
    p.helicopter.mainrotor.b = 3;

    hh_result result = HH_ERROR_INTERNAL;
    const std::string full = to_xml(p, HH_XML_HELICOPTER, nullptr, 0, &result);
    CHECK(result == HH_OK);
    ModelParams back = defaults_from_api();
    load(back, full, HH_XML_AUTO, &result);
    CHECK(result == HH_OK);
    CHECK(same_values(back, p));

    const std::string reduced = to_xml(p, HH_XML_HELICOPTER, nullptr, HH_XML_WRITE_REDUCED, &result);
    CHECK(result == HH_OK);
    CHECK(reduced.size() < full.size() / 4);
    CHECK(reduced.find("<mass_total>") != std::string::npos);
    CHECK(reduced.find("<Kp>") == std::string::npos);
    ModelParams from_reduced = defaults_from_api();
    load(from_reduced, reduced, HH_XML_HELICOPTER);
    CHECK(same_values(from_reduced, p));

    const char* base = "<stru_transmitter_and_helicopter><transmitter><countdown_minutes><val>9</val></countdown_minutes></transmitter>"
                       "</stru_transmitter_and_helicopter>";
    const std::string merged = to_xml(p, HH_XML_HELICOPTER, base, 0, &result);
    CHECK(result == HH_OK);
    CHECK(merged.find("<countdown_minutes>") != std::string::npos);
    ModelParams from_merged = defaults_from_api();
    CHECK(load(from_merged, merged, HH_XML_HELICOPTER).empty());  // the Unity only elements raise no warning
    CHECK(same_values(from_merged, p));

    // the size query: null buffer
    int32_t length = 0;
    CHECK(hh_params_to_xml_text(&p, kSize, HH_XML_HELICOPTER, nullptr, 0, nullptr, 0, &length) == HH_ERROR_BUFFER_TOO_SMALL);
    CHECK(static_cast<std::size_t>(length) == full.size());
}

TEST_CASE("params api: writing reports its errors")
{
    ModelParams p = defaults_from_api();
    hh_result result = HH_OK;

    to_xml(p, HH_XML_MAINROTOR_MECHANICS, nullptr, 0, &result);
    // the argument check happens before any buffer is written: nothing to look at, only the code
    CHECK(result == HH_ERROR_INVALID_ARGUMENT);

    const std::string wrong_root = to_xml(p, HH_XML_HELICOPTER, "<stru_scenery/>", 0, &result);
    CHECK(result == HH_ERROR_PARSE);
    CHECK(wrong_root.find("stru_scenery") != std::string::npos);

    p.helicopter.mass_total = std::numeric_limits<double>::infinity();
    const std::string not_finite = to_xml(p, HH_XML_HELICOPTER, nullptr, 0, &result);
    CHECK(result == HH_ERROR_MODEL);
    CHECK(not_finite.find("mass_total") != std::string::npos);

    p.helicopter.mass_total = 3.9;
    to_xml(p, HH_XML_HELICOPTER, "<stru_transmitter_and_helicopter/>", HH_XML_WRITE_REDUCED, &result);
    CHECK(result == HH_ERROR_INVALID_ARGUMENT);
}

TEST_CASE("params api: calculated parameters follow the inputs and validation lists the violations")
{
    ModelParams p = defaults_from_api();
    p.helicopter.accumulator.cell_count = 10;
    CHECK(hh_params_update_calculated(&p, kSize) == HH_OK);
    CHECK(p.helicopter.accumulator.voltage == doctest::Approx(10 * p.helicopter.accumulator.voltage_per_cell));

    char message[1024];
    int32_t count = -1;
    CHECK(hh_params_validate(&p, kSize, message, sizeof message, &count) == HH_OK);
    CHECK(count == 0);
    CHECK(std::string(message).empty());

    p.helicopter.mass_total = 1e6;
    p.helicopter.mainrotor.R = -1;
    CHECK(hh_params_validate(&p, kSize, message, sizeof message, &count) == HH_OK);
    CHECK(count == 2);
    CHECK(std::string(message).find("mass_total") != std::string::npos);
    CHECK(std::string(message).find("mainrotor/R") != std::string::npos);
}

TEST_CASE("params api: parameters set by struct and by XML give the same simulation")
{
    hh_sim* by_xml = nullptr;
    hh_sim* by_struct = nullptr;
    REQUIRE(hh_sim_create(&by_xml) == HH_OK);
    REQUIRE(hh_sim_create(&by_struct) == HH_OK);

    REQUIRE(hh_sim_load_xml_text(by_xml, kHeliXml, "heli", HH_XML_AUTO) == HH_OK);
    ModelParams p = defaults_from_api();
    load(p, kHeliXml, HH_XML_AUTO);
    REQUIRE(hh_sim_set_parameters(by_struct, &p, kSize) == HH_OK);

    ModelParams from_xml_sim;
    ModelParams from_struct_sim;
    REQUIRE(hh_sim_get_parameters(by_xml, &from_xml_sim, kSize) == HH_OK);
    REQUIRE(hh_sim_get_parameters(by_struct, &from_struct_sim, kSize) == HH_OK);
    CHECK(same_values(from_xml_sim, from_struct_sim));
    CHECK(same_values(from_struct_sim, p));
    CHECK(hh_sim_set_parameters(by_struct, &p, kSize - 8) == HH_ERROR_INVALID_ARGUMENT);

    hh_reset_params reset;
    hh_reset_params_init(&reset);
    hh_sim_inputs inputs;
    hh_sim_inputs_init(&inputs);
    hh_sim_outputs a{};
    hh_sim_outputs b{};
    a.struct_size = b.struct_size = sizeof(hh_sim_outputs);
    REQUIRE(hh_sim_reset(by_xml, &reset) == HH_OK);
    REQUIRE(hh_sim_reset(by_struct, &reset) == HH_OK);
    for (int i = 0; i < 40; ++i) {
        REQUIRE(hh_sim_step_fixed(by_xml, &inputs, &a) == HH_OK);
        REQUIRE(hh_sim_step_fixed(by_struct, &inputs, &b) == HH_OK);
    }
    CHECK(a.position_O[1] == b.position_O[1]);
    CHECK(a.mainrotor_speed == b.mainrotor_speed);
    CHECK(a.motor_speed == b.motor_speed);

    // live tuning through the struct: the next steps differ from the untouched twin
    p.helicopter.mass_total = 4.4;
    REQUIRE(hh_sim_set_parameters(by_struct, &p, kSize) == HH_OK);
    REQUIRE(hh_sim_update_parameters(by_struct) == HH_OK);
    for (int i = 0; i < 40; ++i) {
        REQUIRE(hh_sim_step_fixed(by_xml, &inputs, &a) == HH_OK);
        REQUIRE(hh_sim_step_fixed(by_struct, &inputs, &b) == HH_OK);
    }
    CHECK(a.position_O[1] != b.position_O[1]);

    hh_sim_destroy(by_xml);
    hh_sim_destroy(by_struct);
}

TEST_CASE("params api: a parameter file below a folder with non ASCII characters loads")
{
    const std::filesystem::path folder = std::filesystem::temp_directory_path() / std::filesystem::path(u8"M\u00fcller_hoverhere_test");
    std::filesystem::create_directories(folder);
    const std::filesystem::path file = folder / "heli.xml";
    {
        std::ofstream out(file, std::ios::binary);
        out << kHeliXml;
    }
    const std::u8string utf8 = file.u8string();

    hh_sim* sim = nullptr;
    REQUIRE(hh_sim_create(&sim) == HH_OK);
    CHECK(hh_sim_load_xml(sim, reinterpret_cast<const char*>(utf8.c_str()), HH_XML_AUTO) == HH_OK);
    ModelParams p;
    REQUIRE(hh_sim_get_parameters(sim, &p, kSize) == HH_OK);
    CHECK(p.helicopter.mass_total == 3.9);
    hh_sim_destroy(sim);
    std::filesystem::remove_all(folder);
}

TEST_CASE("params api: the simulation settings document can be loaded into a simulation")
{
    hh_sim* sim = nullptr;
    REQUIRE(hh_sim_create(&sim) == HH_OK);
    CHECK(hh_sim_load_xml_text(sim, "<stru_simulation><various><V_h><val>0.2</val></V_h></various></stru_simulation>", "sim", HH_XML_SIMULATION) == HH_OK);
    ModelParams p;
    REQUIRE(hh_sim_get_parameters(sim, &p, kSize) == HH_OK);
    CHECK(p.simulation.various.V_h == 0.2);
    hh_sim_destroy(sim);
}

TEST_CASE("params api: bool bytes and list counts of a foreign block are made valid")
{
    constexpr const char* kInvert = "helicopter/transmission/invert_motor2maingear_transmission";
    constexpr const char* kTailExists = "helicopter/tailrotor/rotor_exists";
    constexpr const char* kUsual = "helicopter/collision/positions_usual";
    constexpr const char* kLeft = "helicopter/collision/positions_left";

    ModelParams clean = defaults_from_api();
    *raw_field(clean, kInvert) = 1;
    REQUIRE(hh_params_update_calculated(&clean, kSize) == HH_OK);

    ModelParams p = defaults_from_api();
    *raw_field(p, kInvert) = 2;
    *raw_field(p, kTailExists) = 7;
    poke_int(p, kUsual, 99);
    poke_int(p, kLeft, -5);

    SUBCASE("update_calculated")
    {
        REQUIRE(hh_params_update_calculated(&p, kSize) == HH_OK);
        CHECK(*raw_field(p, kInvert) == 1);
        CHECK(*raw_field(p, kTailExists) == 1);
        CHECK(peek_int(p, kUsual) == 8);
        CHECK(peek_int(p, kLeft) == 0);
        // the same calculated gear ratio as for the proper bool value 1
        CHECK(p.helicopter.transmission.n_mo2mr == clean.helicopter.transmission.n_mo2mr);
    }
    SUBCASE("the writer does not read behind the list")
    {
        hh_result result = HH_ERROR_INTERNAL;
        const std::string xml = to_xml(p, HH_XML_HELICOPTER, nullptr, 0, &result);
        REQUIRE(result == HH_OK);
        std::size_t points = 0;
        for (std::size_t at = xml.find("<Vector3>"); at != std::string::npos; at = xml.find("<Vector3>", at + 1)) {
            ++points;
        }
        CHECK(points == 8);
        CHECK(xml.find("<invert_motor2maingear_transmission>") != std::string::npos);
    }
    SUBCASE("the simulation keeps a valid copy")
    {
        hh_sim* sim = nullptr;
        REQUIRE(hh_sim_create(&sim) == HH_OK);
        REQUIRE(hh_sim_set_parameters(sim, &p, kSize) == HH_OK);
        ModelParams back;
        REQUIRE(hh_sim_get_parameters(sim, &back, kSize) == HH_OK);
        CHECK(*raw_field(back, kInvert) == 1);
        CHECK(*raw_field(back, kTailExists) == 1);
        CHECK(peek_int(back, kUsual) == 8);
        CHECK(peek_int(back, kLeft) == 0);
        hh_sim_destroy(sim);
    }
    SUBCASE("validate")
    {
        char message[256];
        int32_t count = -1;
        CHECK(hh_params_validate(&p, kSize, message, sizeof message, &count) == HH_OK);
        CHECK(count == 0);
    }
}

TEST_CASE("params api: an enum outside its options is refused by reset and by live updates")
{
    constexpr const char* kConfiguration = "helicopter/rotor_systems_configuration";
    ModelParams p = defaults_from_api();
    hh_sim* sim = nullptr;
    REQUIRE(hh_sim_create(&sim) == HH_OK);
    REQUIRE(hh_sim_set_parameters(sim, &p, kSize) == HH_OK);
    hh_reset_params reset;
    hh_reset_params_init(&reset);
    REQUIRE(hh_sim_reset(sim, &reset) == HH_OK);

    poke_int(p, kConfiguration, 5);
    REQUIRE(hh_sim_set_parameters(sim, &p, kSize) == HH_OK);
    CHECK(hh_sim_update_parameters(sim) == HH_ERROR_MODEL);
    char message[256];
    REQUIRE(hh_sim_get_message(sim, message, sizeof message) > 0);
    CHECK(std::string(message).find("rotor_systems_configuration") != std::string::npos);
    CHECK(hh_sim_reset(sim, &reset) == HH_ERROR_MODEL);

    poke_int(p, kConfiguration, -1);
    REQUIRE(hh_sim_set_parameters(sim, &p, kSize) == HH_OK);
    CHECK(hh_sim_reset(sim, &reset) == HH_ERROR_MODEL);

    poke_int(p, kConfiguration, 0);
    REQUIRE(hh_sim_set_parameters(sim, &p, kSize) == HH_OK);
    CHECK(hh_sim_reset(sim, &reset) == HH_OK);
    hh_sim_destroy(sim);
}
