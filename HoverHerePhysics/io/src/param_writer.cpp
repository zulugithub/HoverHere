#include "hoverhere/io/param_writer.hpp"

#include <charconv>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <string>
#include <vector>
#include <version>

#include <pugixml.hpp>

namespace hoverhere::io {
namespace {

using params::DocumentInfo;
using params::ParamDescriptor;
using params::ParamDocument;
using params::ParamType;

// Shortest text that reads back to the same double, independent of the locale.
std::string format_real(const double v)
{
#if defined(__cpp_lib_to_chars) && __cpp_lib_to_chars >= 201611L
    char buffer[64];
    const auto [end, ec] = std::to_chars(buffer, buffer + sizeof buffer, v);
    return ec == std::errc{} ? std::string(buffer, end) : std::string("0");
#else
    char buffer[64];
    std::snprintf(buffer, sizeof buffer, "%.17g", v);
    std::string text(buffer);
    for (char& c : text) {
        if (c == ',') {
            c = '.';
        }
    }
    return text;
#endif
}

std::vector<std::string_view> split_path(std::string_view path)
{
    std::vector<std::string_view> parts;
    while (!path.empty()) {
        const std::size_t slash = path.find('/');
        parts.push_back(path.substr(0, slash));
        path = slash == std::string_view::npos ? std::string_view{} : path.substr(slash + 1);
    }
    return parts;
}

pugi::xml_node ensure_child(pugi::xml_node parent, const std::string_view name)
{
    const std::string key(name);
    pugi::xml_node child = parent.child(key.c_str());
    return child ? child : parent.append_child(key.c_str());
}

void set_text(pugi::xml_node node, const std::string& text)
{
    node.text().set(text.c_str());
}

class Writer {
public:
    Writer(const params::ModelParams& params, const DocumentInfo& info, const WriteOptions& options)
        : params_(params), info_(info), options_(options), defaults_(params::make_default_params())
    {
    }

    WriteResult run()
    {
        WriteResult result;
        pugi::xml_document doc;
        pugi::xml_node root;
        if (!options_.base_xml.empty()) {
            const pugi::xml_parse_result parsed = doc.load_buffer(options_.base_xml.data(), options_.base_xml.size(),
                                                                  pugi::parse_default | pugi::parse_comments | pugi::parse_pi, pugi::encoding_auto);
            if (!parsed) {
                result.error = std::string("the base document is not well formed XML: ") + parsed.description();
                result.status = WriteStatus::BadBase;
                return result;
            }
            root = doc.document_element();
            if (!root || info_.root_element != root.name()) {
                result.error = "the base document has the root element '" + std::string(root ? root.name() : "") + "' but '" +
                               std::string(info_.root_element) + "' is expected";
                result.status = WriteStatus::BadBase;
                return result;
            }
        } else {
            root = doc.append_child(std::string(info_.root_element).c_str());
        }

        for (const ParamDescriptor& d : params::model_param_descriptors()) {
            if (d.document != info_.id || d.calculated || (options_.reduced && equals_default(d))) {
                continue;
            }
            if (!write_leaf(d, root, result.error)) {
                result.status = WriteStatus::BadValue;
                return result;
            }
        }

        pugi::xml_node declaration = doc.prepend_child(pugi::node_declaration);
        declaration.append_attribute("version") = "1.0";
        declaration.append_attribute("encoding") = "utf-8";

        struct Sink : pugi::xml_writer {
            std::string* out;
            void write(const void* data, const std::size_t size) override { out->append(static_cast<const char*>(data), size); }
        } sink;
        sink.out = &result.text;
        doc.save(sink, "  ", pugi::format_default | pugi::format_no_declaration, pugi::encoding_utf8);
        return result;
    }

private:
    bool equals_default(const ParamDescriptor& d) const
    {
        const std::size_t count = params::value_count(&params_, d);
        if (count != params::value_count(&defaults_, d)) {
            return false;
        }
        for (std::size_t i = 0; i < count; ++i) {
            if (params::read_component(&params_, d, i) != params::read_component(&defaults_, d, i)) {
                return false;
            }
        }
        return true;
    }

    bool write_leaf(const ParamDescriptor& d, const pugi::xml_node& root, std::string& error) const
    {
        const std::size_t count = params::value_count(&params_, d);
        for (std::size_t i = 0; i < count; ++i) {
            if (!std::isfinite(params::read_component(&params_, d, i))) {
                error = "the parameter '" + std::string(d.path) + "' is not a finite number";
                return false;
            }
        }

        pugi::xml_node element = root;
        for (const std::string_view part : split_path(d.xml_path)) {
            element = ensure_child(element, part);
        }

        switch (d.type) {
        case ParamType::Real:
            set_text(ensure_child(element, "val"), format_real(params::read_component(&params_, d, 0)));
            return true;
        case ParamType::Int:
        case ParamType::Enum:
            set_text(ensure_child(element, "val"), std::to_string(static_cast<std::int32_t>(std::llround(params::read_component(&params_, d, 0)))));
            return true;
        case ParamType::Bool:
            set_text(ensure_child(element, "val"), params::read_component(&params_, d, 0) != 0.0 ? "true" : "false");
            return true;
        case ParamType::Vec3:
        case ParamType::Bank:
            write_xyz(ensure_child(element, "vect3"), d, 0);
            return true;
        case ParamType::PointList: {
            pugi::xml_node list = ensure_child(element, "vect3");
            while (list.remove_child("Vector3")) {
            }
            for (std::size_t i = 0; i < count / 3; ++i) {
                write_xyz(list.append_child("Vector3"), d, 3 * i);
            }
            return true;
        }
        case ParamType::Mat3:
            break;
        }
        error = "the parameter '" + std::string(d.path) + "' has a type that cannot be written";
        return false;
    }

    void write_xyz(pugi::xml_node vec, const ParamDescriptor& d, const std::size_t first) const
    {
        static constexpr const char* axes[3] = {"x", "y", "z"};
        for (std::size_t axis = 0; axis < 3; ++axis) {
            set_text(ensure_child(vec, axes[axis]), format_real(params::read_component(&params_, d, first + axis)));
        }
    }

    const params::ModelParams& params_;
    const DocumentInfo& info_;
    const WriteOptions& options_;
    params::ModelParams defaults_;
};

}  // namespace

WriteResult write_parameters_to_text(const params::ModelParams& params, const ParamDocument document, const WriteOptions& options)
{
    if (document != ParamDocument::Heli && document != ParamDocument::Scenery && document != ParamDocument::Simulation) {
        WriteResult result;
        result.error = "not a parameter document: only the helicopter, scenery and simulation files can be written";
        result.status = WriteStatus::WrongDocument;
        return result;
    }
    if (options.reduced && !options.base_xml.empty()) {
        WriteResult result;
        result.error = "a reduced document cannot be merged into a base document (default valued parameters would keep the value of the base)";
        result.status = WriteStatus::BadOptions;
        return result;
    }
    return Writer(params, params::document_info(document), options).run();
}

}  // namespace hoverhere::io
