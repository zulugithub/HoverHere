#include <algorithm>
#include <clocale>
#include <cstdint>
#include <cstdio>
#include <filesystem>
#include <fstream>
#include <limits>
#include <sstream>
#include <string>
#include <vector>

#include <doctest/doctest.h>

#include "hoverhere/io/number_text.hpp"
#include "hoverhere/io/param_loader.hpp"
#include "hoverhere/io/param_writer.hpp"

namespace fs = std::filesystem;
namespace io = hoverhere::io;
using namespace hoverhere::params;

namespace {

std::string read_file(const fs::path& file)
{
    std::ifstream in(file, std::ios::binary);
    std::ostringstream buffer;
    buffer << in.rdbuf();
    return buffer.str();
}

std::size_t count_of(const std::string& text, const std::string& fragment)
{
    std::size_t n = 0;
    for (std::size_t at = text.find(fragment); at != std::string::npos; at = text.find(fragment, at + fragment.size())) {
        ++n;
    }
    return n;
}

// Paths of the non calculated leaves of `document` whose values differ between a and b (empty: equal).
std::vector<std::string> differences(const ModelParams& a, const ModelParams& b, const ParamDocument document)
{
    std::vector<std::string> out;
    for (const ParamDescriptor& d : model_param_descriptors()) {
        if (d.document != document || d.calculated) {
            continue;
        }
        const std::size_t count = value_count(&a, d);
        bool same = count == value_count(&b, d);
        for (std::size_t i = 0; same && i < count; ++i) {
            same = read_component(&a, d, i) == read_component(&b, d, i);
        }
        if (!same) {
            out.emplace_back(d.path);
        }
    }
    return out;
}

// A value inside the bounds of the descriptor that differs from `current` (unbounded: a shift).
double moved(const ParamDescriptor& d, const double current, const std::size_t index)
{
    const double fraction = 0.1 + 0.8 * static_cast<double>((index * 7919) % 97) / 97.0;
    if (d.min > -kUnbounded && d.max < kUnbounded) {
        const double v = d.min + (d.max - d.min) * fraction;
        return v != current ? v : d.min + (d.max - d.min) * (1.0 - fraction);
    }
    return current + 0.0137 * static_cast<double>(index);
}

// Every non calculated leaf gets a value inside its bounds that differs from its default (lists get 2 to 4 points).
ModelParams scrambled()
{
    ModelParams p = make_default_params();
    std::size_t index = 0;
    for (const ParamDescriptor& d : model_param_descriptors()) {
        if (d.calculated) {
            continue;
        }
        ++index;
        switch (d.type) {
        case ParamType::Real:
            write_component(&p, d, 0, moved(d, read_component(&p, d, 0), index));
            break;
        case ParamType::Int:
            write_component(&p, d, 0, d.max < kUnbounded && read_component(&p, d, 0) >= d.max ? d.min : read_component(&p, d, 0) + 1);
            break;
        case ParamType::Enum:
            write_component(&p, d, 0, static_cast<double>((static_cast<std::uint32_t>(read_component(&p, d, 0)) + 1) % d.option_count));
            break;
        case ParamType::Bool:
            write_component(&p, d, 0, read_component(&p, d, 0) != 0.0 ? 0.0 : 1.0);
            break;
        case ParamType::Vec3:
        case ParamType::Bank:
            for (std::size_t c = 0; c < 3; ++c) {
                write_component(&p, d, c, moved(d, read_component(&p, d, c), index + c));
            }
            break;
        case ParamType::PointList: {
            const std::size_t points = std::min<std::size_t>(2 + index % 3, d.capacity);
            set_list_count(&p, d, points);
            for (std::size_t i = 0; i < 3 * points; ++i) {
                write_component(&p, d, i, 0.01 * static_cast<double>(index) + 0.1 * static_cast<double>(i) - 0.123456789012345);
            }
            break;
        }
        case ParamType::Mat3:
            break;
        }
    }
    return p;
}

constexpr ParamDocument kDocuments[] = {ParamDocument::Heli, ParamDocument::Scenery, ParamDocument::Simulation};

}  // namespace

TEST_CASE("a written document is read back to exactly the same values")
{
    const ModelParams values = scrambled();
    for (const ParamDocument document : kDocuments) {
        const io::WriteResult written = io::write_parameters_to_text(values, document);
        INFO(document_info(document).name);
        REQUIRE_MESSAGE(written.ok(), written.error);

        ModelParams loaded = make_default_params();
        const io::LoadReport report = io::load_parameters_from_text(written.text, "written.xml", document, loaded);
        INFO(report.format());
        CHECK(report.ok());
        CHECK(report.diagnostics.empty());
        CHECK(differences(values, loaded, document).empty());
        for (const ParamDocument other : kDocuments) {
            if (other != document) {
                CHECK(differences(make_default_params(), loaded, other).empty());  // the other documents' leaves stay default
            }
        }
    }
}

TEST_CASE("the default parameters survive a round trip, calculated parameters are not written")
{
    const ModelParams defaults = make_default_params();
    const io::WriteResult written = io::write_parameters_to_text(defaults, ParamDocument::Heli);
    REQUIRE(written.ok());
    CHECK(written.text.rfind("<?xml version=\"1.0\" encoding=\"utf-8\"?>", 0) == 0);
    CHECK(count_of(written.text, "<stru_transmitter_and_helicopter") == 1);
    CHECK(written.text.find("<dirLH") == std::string::npos);
    CHECK(written.text.find("<n_mo2mr") == std::string::npos);
    CHECK(written.text.find("<voltage>") == std::string::npos);

    ModelParams loaded = make_default_params();
    REQUIRE(io::load_parameters_from_text(written.text, "written.xml", ParamDocument::Heli, loaded).ok());
    CHECK(differences(defaults, loaded, ParamDocument::Heli).empty());
}

TEST_CASE("the numbers are written with the shortest text that reads back exactly")
{
    ModelParams p = make_default_params();
    p.helicopter.mass_total = 0.1 + 0.2;  // 0.30000000000000004
    p.helicopter.mainrotor.R = 1.0 / 3.0;
    p.helicopter.governor.Kp = 1e-7;
    p.helicopter.accumulator.cell_count = -3;
    const io::WriteResult written = io::write_parameters_to_text(p, ParamDocument::Heli);
    REQUIRE(written.ok());
    CHECK(written.text.find("<mass_total>\n      <val>0.30000000000000004</val>") != std::string::npos);
    CHECK(written.text.find("<val>-3</val>") != std::string::npos);
    CHECK(written.text.find(',') == std::string::npos);

    ModelParams loaded = make_default_params();
    REQUIRE(io::load_parameters_from_text(written.text, "written.xml", ParamDocument::Heli, loaded).ok());
    CHECK(loaded.helicopter.mass_total == p.helicopter.mass_total);
    CHECK(loaded.helicopter.mainrotor.R == p.helicopter.mainrotor.R);
    CHECK(loaded.helicopter.governor.Kp == p.helicopter.governor.Kp);
    CHECK(loaded.helicopter.accumulator.cell_count == -3);
}

TEST_CASE("a reduced document contains only what differs from the defaults")
{
    ModelParams p = make_default_params();
    p.helicopter.mass_total = 0.988;
    p.helicopter.governor.target_rpm = {{1800, 2000, 2400}};
    p.helicopter.collision.positions_left.count = 1;
    p.helicopter.collision.positions_left.items[0] = {{0.25, -0.31, -0.14}};

    io::WriteOptions options;
    options.reduced = true;
    const io::WriteResult written = io::write_parameters_to_text(p, ParamDocument::Heli, options);
    REQUIRE(written.ok());
    CHECK(written.text.find("<mass_total>") != std::string::npos);
    CHECK(written.text.find("<target_rpm>") != std::string::npos);
    CHECK(written.text.find("<positions_left>") != std::string::npos);
    CHECK(written.text.find("<Kp>") == std::string::npos);
    CHECK(written.text.find("<mainrotor>") == std::string::npos);

    ModelParams loaded = make_default_params();
    REQUIRE(io::load_parameters_from_text(written.text, "reduced.xml", ParamDocument::Heli, loaded).ok());
    CHECK(differences(p, loaded, ParamDocument::Heli).empty());

    // nothing differs: an empty overlay that still loads
    const io::WriteResult empty = io::write_parameters_to_text(make_default_params(), ParamDocument::Heli, options);
    REQUIRE(empty.ok());
    CHECK(empty.text.find("<helicopter>") == std::string::npos);
    ModelParams again = make_default_params();
    CHECK(io::load_parameters_from_text(empty.text, "empty.xml", ParamDocument::Heli, again).ok());
}

TEST_CASE("parameters are merged into a base document and everything else in it stays")
{
    const std::string base = R"(<?xml version="1.0" encoding="utf-8"?>
<stru_transmitter_and_helicopter xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema">
  <transmitter>
    <countdown_minutes><val>7</val></countdown_minutes>
  </transmitter>
  <helicopter>
    <name>Test_Heli</name>
    <mass_total>
      <hint>stale hint</hint>
      <val>1.5</val>
      <min>0.1</min>
    </mass_total>
    <visual_effects>
      <mainrotor_blur_transparency><val>0.5</val></mainrotor_blur_transparency>
    </visual_effects>
  </helicopter>
</stru_transmitter_and_helicopter>)";

    const ModelParams values = scrambled();
    io::WriteOptions options;
    options.base_xml = base;
    const io::WriteResult written = io::write_parameters_to_text(values, ParamDocument::Heli, options);
    REQUIRE_MESSAGE(written.ok(), written.error);

    CHECK(written.text.find("xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\"") != std::string::npos);
    CHECK(written.text.find("<countdown_minutes>") != std::string::npos);
    CHECK(written.text.find("<name>Test_Heli</name>") != std::string::npos);
    CHECK(written.text.find("<mainrotor_blur_transparency>") != std::string::npos);
    CHECK(written.text.find("<hint>stale hint</hint>") != std::string::npos);  // metadata of an existing element is not touched
    CHECK(count_of(written.text, "<mass_total>") == 1);
    CHECK(count_of(written.text, "<helicopter>") == 1);
    CHECK(count_of(written.text, "<?xml") == 1);
    CHECK(written.text.find("<val>1.5</val>") == std::string::npos);  // replaced

    ModelParams loaded = make_default_params();
    const io::LoadReport report = io::load_parameters_from_text(written.text, "merged.xml", ParamDocument::Heli, loaded);
    INFO(report.format());
    CHECK(report.ok());
    CHECK(report.diagnostics.empty());  // the Unity only elements are known and ignored
    CHECK(differences(values, loaded, ParamDocument::Heli).empty());

    // writing the same values again into the result changes nothing
    options.base_xml = written.text;
    const io::WriteResult twice = io::write_parameters_to_text(values, ParamDocument::Heli, options);
    REQUIRE(twice.ok());
    CHECK(twice.text == written.text);
}

TEST_CASE("a list that shrinks loses its old entries in the base document")
{
    ModelParams p = make_default_params();
    p.helicopter.collision.positions_usual.count = 3;
    for (std::size_t i = 0; i < 3; ++i) {
        p.helicopter.collision.positions_usual.items[i] = {{static_cast<double>(i), 0.0, 1.0}};
    }
    const io::WriteResult first = io::write_parameters_to_text(p, ParamDocument::Heli);
    REQUIRE(first.ok());
    CHECK(count_of(first.text, "<Vector3>") == 3);

    p.helicopter.collision.positions_usual.count = 1;
    io::WriteOptions options;
    options.base_xml = first.text;
    const io::WriteResult second = io::write_parameters_to_text(p, ParamDocument::Heli, options);
    REQUIRE(second.ok());
    CHECK(count_of(second.text, "<Vector3>") == 1);
}

TEST_CASE("a base document keeps its comments and processing instructions")
{
    const std::string base = R"(<?xml version="1.0" encoding="utf-8"?>
<!-- file comment -->
<?hand-edited by="the user"?>
<stru_transmitter_and_helicopter>
  <helicopter>
    <!-- the mass of the model -->
    <mass_total><val>1.5</val></mass_total>
  </helicopter>
</stru_transmitter_and_helicopter>)";

    io::WriteOptions options;
    options.base_xml = base;
    const io::WriteResult written = io::write_parameters_to_text(scrambled(), ParamDocument::Heli, options);
    REQUIRE_MESSAGE(written.ok(), written.error);
    CHECK(written.text.find("<!-- file comment -->") != std::string::npos);
    CHECK(written.text.find("<!-- the mass of the model -->") != std::string::npos);
    CHECK(written.text.find("<?hand-edited by=\"the user\"?>") != std::string::npos);
    CHECK(count_of(written.text, "<?xml") == 1);
}

TEST_CASE("a reduced document cannot be merged into a base document")
{
    io::WriteOptions options;
    options.reduced = true;
    options.base_xml = "<stru_transmitter_and_helicopter><helicopter><mass_total><val>5</val></mass_total></helicopter></stru_transmitter_and_helicopter>";
    const io::WriteResult refused = io::write_parameters_to_text(make_default_params(), ParamDocument::Heli, options);
    CHECK(refused.status == io::WriteStatus::BadOptions);
    CHECK(refused.text.empty());
    CHECK_FALSE(refused.error.empty());
}

TEST_CASE("writing is refused for wrong documents, bad bases and non finite values")
{
    const ModelParams defaults = make_default_params();
    CHECK_FALSE(io::write_parameters_to_text(defaults, ParamDocument::MainrotorMechanics).ok());

    io::WriteOptions options;
    options.base_xml = "<stru_scenery/>";
    const io::WriteResult wrong_root = io::write_parameters_to_text(defaults, ParamDocument::Heli, options);
    CHECK_FALSE(wrong_root.ok());
    CHECK(wrong_root.error.find("stru_scenery") != std::string::npos);
    CHECK(wrong_root.text.empty());

    options.base_xml = "<stru_transmitter_and_helicopter><helicopter>";
    CHECK_FALSE(io::write_parameters_to_text(defaults, ParamDocument::Heli, options).ok());

    ModelParams bad = make_default_params();
    bad.helicopter.mass_total = std::numeric_limits<double>::quiet_NaN();
    const io::WriteResult nan_result = io::write_parameters_to_text(bad, ParamDocument::Heli);
    CHECK_FALSE(nan_result.ok());
    CHECK(nan_result.error.find("mass_total") != std::string::npos);
}

TEST_CASE("every shipped parameter file survives load, write and load")
{
    const fs::path assets = HOVERHERE_UNITY_ASSETS_DIR;
    std::vector<std::pair<fs::path, ParamDocument>> files;
    for (const auto& [root, document] : {std::pair{assets / "StreamingAssets" / "Helicopters", ParamDocument::Heli},
                                         std::pair{assets / "StreamingAssets" / "Skymaps", ParamDocument::Scenery}}) {
        if (!fs::exists(root)) {
            continue;
        }
        for (const auto& entry : fs::recursive_directory_iterator(root)) {
            const std::string name = entry.path().filename().string();
            if (entry.is_regular_file() && name.find("_parameter_file") != std::string::npos && entry.path().extension() == ".xml") {
                files.emplace_back(entry.path(), document);
            }
        }
    }
    if (files.empty()) {
        WARN_MESSAGE(false, "Unity assets not found at " << assets.string() << ", test skipped");
        return;
    }

    for (const auto& [file, document] : files) {
        INFO(file.string());
        const std::string text = read_file(file);
        ModelParams from_file = make_default_params();
        REQUIRE(io::load_parameters_from_text(text, file.string(), document, from_file).ok());

        // the file itself as base (it carries the Unity only elements) and a fresh document
        for (const bool with_base : {false, true}) {
            io::WriteOptions options;
            options.base_xml = with_base ? std::string_view(text) : std::string_view();
            const io::WriteResult written = io::write_parameters_to_text(from_file, document, options);
            REQUIRE_MESSAGE(written.ok(), written.error);
            ModelParams again = make_default_params();
            const io::LoadReport report = io::load_parameters_from_text(written.text, "written.xml", document, again);
            INFO(report.format());
            CHECK(report.ok());
            CHECK(differences(from_file, again, document).empty());
        }
    }
}

namespace {

// Leaves the C locale as it found it.
struct NumericLocaleGuard {
    std::string saved;
    NumericLocaleGuard()
    {
        const char* current = std::setlocale(LC_NUMERIC, nullptr);
        saved = current != nullptr ? current : "C";
    }
    ~NumericLocaleGuard() { std::setlocale(LC_NUMERIC, saved.c_str()); }
    NumericLocaleGuard(const NumericLocaleGuard&) = delete;
    NumericLocaleGuard& operator=(const NumericLocaleGuard&) = delete;
};

bool use_decimal_comma_locale()
{
    for (const char* name : {"de-DE", "German_Germany.1252", "German", "de_DE.UTF-8", "de_DE", "fr-FR", "French_France.1252", "fr_FR.UTF-8"}) {
        if (std::setlocale(LC_NUMERIC, name) != nullptr && std::localeconv()->decimal_point[0] == ',') {
            return true;
        }
    }
    return false;
}

const double kSamples[] = {0.0, 1.0, -1.0, 0.988, 0.1 + 0.2, 123456.789, -0.0003125, 1e-7, 2.5e17, 1.7976931348623157e308, 3.9e-310, 1.0 / 3.0, 0.7853981633974483};

}  // namespace

TEST_CASE("number text: the portable fallback writes text that reads back and reads what the standard library reads")
{
    for (const double v : kSamples) {
        INFO(v);
        const std::string portable = io::format_real_portable(v);
        double back = -1;
        REQUIRE(io::parse_real_portable(portable, back));
        CHECK(back == v);
        CHECK(portable.find(',') == std::string::npos);

        // both implementations agree on the value of the text of the other one
        double a = 0;
        double b = 0;
        const std::string standard = io::format_real(v);
        REQUIRE(io::parse_real(standard, a));
        REQUIRE(io::parse_real_portable(standard, b));
        CHECK(a == v);
        CHECK(b == v);
    }
    CHECK(io::format_real_portable(0.988) == "0.988");
    CHECK(io::format_real_portable(1e-7) == "1e-07");  // C library exponent form, still valid for both readers
}

TEST_CASE("number text: only plain decimal numbers are accepted")
{
    for (const char* text : {"", "+1", " 1", "1 ", "1,5", "0x10", "inf", "nan", "-", ".", "e5", "1e", "1e+", "1.5.2", "--1", "1e999", "1f"}) {
        INFO(text);
        double v = 42;
        CHECK_FALSE(io::parse_real(text, v));
        CHECK_FALSE(io::parse_real_portable(text, v));
        CHECK(v == 42);
    }
    for (const char* text : {"5.", ".5", "-.5", "0", "-0", "1E3", "1e-3", "007.25", "1e+3"}) {
        INFO(text);
        double a = 0;
        double b = 0;
        CHECK(io::parse_real(text, a));
        CHECK(io::parse_real_portable(text, b));
        CHECK(a == b);
    }
}

TEST_CASE("number text: a decimal comma locale of the host process does not change the parameter files")
{
    const NumericLocaleGuard guard;
    if (!use_decimal_comma_locale()) {
        WARN_MESSAGE(false, "no decimal comma locale is installed, test skipped");
        return;
    }
    char printed[32];
    std::snprintf(printed, sizeof printed, "%.3f", 0.988);
    REQUIRE(std::string(printed) == "0,988");  // the C library really is in the comma locale

    for (const double v : kSamples) {
        INFO(v);
        const std::string portable = io::format_real_portable(v);
        CHECK(portable.find(',') == std::string::npos);
        double back = -1;
        CHECK(io::parse_real_portable(portable, back));
        CHECK(back == v);
        CHECK(io::parse_real_portable(io::format_real(v), back));
        CHECK(back == v);
        CHECK(io::parse_real(portable, back));
        CHECK(back == v);
    }
    CHECK(io::format_real_portable(0.988) == "0.988");

    // the complete chain: a parameter file is read and written in the comma locale
    ModelParams p = make_default_params();
    const io::LoadReport report = io::load_parameters_from_text(
        "<stru_transmitter_and_helicopter><helicopter><mass_total><val>3.9</val></mass_total></helicopter></stru_transmitter_and_helicopter>", "locale.xml",
        ParamDocument::Heli, p);
    CHECK(report.ok());
    CHECK(p.helicopter.mass_total == 3.9);
    const io::WriteResult written = io::write_parameters_to_text(p, ParamDocument::Heli);
    REQUIRE(written.ok());
    CHECK(written.text.find("<val>3.9</val>") != std::string::npos);
}
