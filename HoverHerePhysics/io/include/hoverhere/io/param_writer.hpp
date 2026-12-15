#pragma once

#include <string>
#include <string_view>

#include "hoverhere/params/params.hpp"

// XML writer of the parameter files used by the Unity application (stru_transmitter_and_helicopter, stru_scenery, stru_simulation).
// It is the inverse of io::load_parameters_from_text: the element layout comes from the same generated descriptor tables, so a file written
// here is read back to exactly the same values. Calculated parameters are never written.
//
// The Unity application keeps parameters that are no physics (camera, lighting, sound, visual effects, ...). Those are written by the C# side
// and handed in as `base_xml`; the physics parameters are inserted into (or updated in) that document, every other element stays untouched.
namespace hoverhere::io {

struct WriteOptions {
    // Write only the parameters that differ from params::make_default_params(), like the overlay files shipped with the helicopters.
    // Cannot be combined with `base_xml`: a default valued parameter is skipped, so a different value in the base would stay.
    bool reduced = false;
    // An existing document of the same kind. Its elements, attributes, comments and the order of its elements are kept; the parameters are
    // updated in place or appended. Empty: a new document is created.
    std::string_view base_xml;
};

enum class WriteStatus { Ok, WrongDocument, BadBase, BadValue, BadOptions };

struct WriteResult {
    std::string text;   // the document (UTF-8, with XML declaration); empty when an error occurred
    std::string error;  // empty on success
    WriteStatus status = WriteStatus::Ok;

    [[nodiscard]] bool ok() const noexcept { return status == WriteStatus::Ok; }
};

// `document` has to be one of the parameter documents (Heli, Scenery, Simulation); the mechanics files are read only.
[[nodiscard]] WriteResult write_parameters_to_text(const params::ModelParams& params, params::ParamDocument document,
                                                   const WriteOptions& options = {});

}  // namespace hoverhere::io
