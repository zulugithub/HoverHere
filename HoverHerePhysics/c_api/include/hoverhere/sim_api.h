#ifndef HOVERHERE_SIM_API_H
#define HOVERHERE_SIM_API_H

/* C API of the HoverHere physics (hoverhere.dll / libhoverhere.so). Everything crosses the boundary as plain structs of sim_types.h; all
 * vectors and quaternions are right handed (see there), the Unity wrapper HoverHereNative.cs converts at its boundary.
 *
 * Typical use (synchronous, one game thread):
 *   hh_sim_create -> hh_sim_load_xml (helicopter parameter file, optionally the scenery file and the two mechanics files) ->
 *   hh_sim_set_ground_mesh -> hh_sim_reset -> every frame: hh_sim_step(frame_dt, inputs, outputs).
 * Physics thread:
 *   ... hh_sim_reset -> hh_sim_thread_start -> every frame: hh_sim_post_inputs, hh_sim_read_outputs (both lock free).
 *
 * Thread safety: one hh_sim handle is used by one thread at a time, except that hh_sim_post_inputs and hh_sim_read_outputs may be called
 * from the game thread while the physics thread runs. Strings are UTF-8. Every function catches C++ exceptions and returns
 * HH_ERROR_INTERNAL; hh_sim_get_message returns the text of the last error or warning of the handle. */

#include <stdint.h>

#include "hoverhere/sim_types.h"

#if defined(_WIN32) || defined(__CYGWIN__)
#  if defined(HOVERHERE_C_API_BUILD)
#    define HH_API __declspec(dllexport)
#  else
#    define HH_API __declspec(dllimport)
#  endif
#elif defined(__GNUC__) || defined(__clang__)
#  define HH_API __attribute__((visibility("default")))
#else
#  define HH_API
#endif

#ifdef __cplusplus
extern "C" {
#endif

/* Incremented on every incompatible change of function signatures or struct layouts. */
#define HH_ABI_VERSION 3u

typedef enum hh_result {
    HH_OK = 0,
    HH_ERROR_INVALID_ARGUMENT = 1,
    HH_ERROR_OUT_OF_MEMORY = 2,
    HH_ERROR_INTERNAL = 3,
    HH_ERROR_INVALID_STATE = 4,      /* e.g. step while the physics thread runs, or no model yet */
    HH_ERROR_IO = 5,                 /* a file could not be read */
    HH_ERROR_PARSE = 6,              /* the XML is malformed or has the wrong kind */
    HH_ERROR_MODEL = 7,              /* the parameters do not describe a physical model */
    HH_ERROR_BUFFER_TOO_SMALL = 8    /* the output buffer is too small, the needed size is returned in the length argument */
} hh_result;

/* Output structs carry the caller's sizeof() in struct_size so the library can stay compatible with older callers. */
typedef struct hh_version_info {
    uint32_t struct_size;
    uint32_t abi_version;
    uint32_t major;
    uint32_t minor;
    uint32_t patch;
} hh_version_info;

/* Same numbers as the document kinds of the parameter schema. */
typedef enum hh_xml_kind {
    HH_XML_AUTO = -1,                /* by the root element of the file */
    HH_XML_HELICOPTER = 0,           /* <helicopter>_parameter_file.xml */
    HH_XML_SCENERY = 1,              /* scenery parameter file (gravity, air, wind) */
    HH_XML_SIMULATION = 2,           /* simulation settings (time scale, friction model); only the parameter set functions use it */
    HH_XML_MAINROTOR_MECHANICS = 3,  /* <helicopter>_mainrotor_mechanics.xml */
    HH_XML_TAILROTOR_MECHANICS = 4   /* <helicopter>_tailrotor_mechanics.xml */
} hh_xml_kind;

enum { HH_MESH_FLIP_WINDING = 1 };   /* flags of hh_sim_set_ground_mesh */
enum { HH_XML_WRITE_REDUCED = 1 };   /* flags of hh_params_to_xml_text: write only the values that differ from the defaults */

typedef struct hh_sim hh_sim;

HH_API uint32_t hh_get_abi_version(void);
HH_API hh_result hh_get_version(hh_version_info* out_info);

/* Fill the structs with the default values (and struct_size). */
HH_API void hh_sim_options_init(hh_sim_options* options);
HH_API void hh_reset_params_init(hh_reset_params* params);
HH_API void hh_sim_inputs_init(hh_sim_inputs* inputs);

HH_API hh_result hh_sim_create(hh_sim** out_sim);
HH_API void hh_sim_destroy(hh_sim* sim);

/* Text of the last error or warning (diagnostics of the XML loaders, model errors) of the handle. Returns the length of the text; copies
 * at most capacity - 1 characters and a terminating zero when buffer is not null. */
HH_API int32_t hh_sim_get_message(hh_sim* sim, char* buffer, int32_t capacity);

/* Parameter files. The files are overlays on the defaults, in the order they are loaded; a new helicopter starts with
 * hh_sim_clear_setup. The model is (re)built by the next hh_sim_reset. Warnings (unknown elements, out of range values) do not fail the
 * call but are available through hh_sim_get_message. hh_sim_load_xml takes the path as UTF-8 text. */
HH_API hh_result hh_sim_clear_setup(hh_sim* sim);
HH_API hh_result hh_sim_load_xml(hh_sim* sim, const char* path, int32_t kind);
HH_API hh_result hh_sim_load_xml_text(hh_sim* sim, const char* xml, const char* source_name, int32_t kind);
HH_API hh_result hh_sim_set_options(hh_sim* sim, const hh_sim_options* options);

/* Parameter sets. A parameter set is the complete block of physics parameters in the units of the parameter files (deg, rpm, mm, ...): the
 * generated struct ModelParams (schema/parameters.yaml), handed over as raw bytes. The caller owns the memory; its layout is described by the
 * generated C# struct ModelParams.g.cs, and hh_params_struct_size / hh_params_schema_fingerprint let a binding check that it was generated from
 * the same schema as the library. All functions that take a parameter set fail with HH_ERROR_INVALID_ARGUMENT when params_size differs from
 * hh_params_struct_size(). The functions are stateless and may be called from any thread.
 *
 * Messages: `message` (may be null) receives the diagnostics as a zero terminated UTF-8 text, truncated to message_capacity; the full length
 * is returned in out_message_length (may be null). */
HH_API const char* hh_params_schema_fingerprint(void);
HH_API uint32_t hh_params_struct_size(void);

/* The default values of all parameters; the calculated parameters (gear ratios, motor constants, rotor axes, ...) are filled in. */
HH_API hh_result hh_params_init_defaults(void* params, uint32_t params_size);

/* Applies a parameter file as an overlay on the values in `params` (kind: HH_XML_AUTO, HELICOPTER, SCENERY or SIMULATION), then refreshes the
 * calculated parameters. Warnings (unknown elements, out of range values) do not fail the call. On HH_ERROR_PARSE `params` is unchanged. */
HH_API hh_result hh_params_load_xml_text(void* params, uint32_t params_size, const char* xml, const char* source_name, int32_t kind,
                                         char* message, int32_t message_capacity, int32_t* out_message_length);

/* Writes the parameters of one document kind (HELICOPTER, SCENERY or SIMULATION) as XML text (UTF-8, zero terminated). base_xml may be null
 * or an existing document of the same kind: its other elements (for example the Unity only parameters) are kept and the physics parameters
 * are inserted or updated (comments of the base stay). flags: HH_XML_WRITE_REDUCED, which cannot be combined with a base_xml
 * (HH_ERROR_INVALID_ARGUMENT). out_length receives the length without the terminating zero. When the buffer is too
 * small (or null) the result is HH_ERROR_BUFFER_TOO_SMALL and out_length is the needed length; a typical document is below 64 KB. On other
 * errors (HH_ERROR_PARSE: base_xml is no document of this kind, HH_ERROR_MODEL: a value is not finite) the buffer receives the error text. */
HH_API hh_result hh_params_to_xml_text(const void* params, uint32_t params_size, int32_t kind, const char* base_xml, uint32_t flags,
                                       char* buffer, int32_t capacity, int32_t* out_length);

/* Recomputes the calculated parameters from the input parameters (call after every change of an input parameter). */
HH_API hh_result hh_params_update_calculated(void* params, uint32_t params_size);

/* Checks every parameter against the bounds of the schema. HH_OK with the number of violations in out_violation_count (0: all fine); the
 * message lists one violation per line. Out of range values are allowed and only reported. */
HH_API hh_result hh_params_validate(const void* params, uint32_t params_size, char* message, int32_t message_capacity,
                                    int32_t* out_violation_count);

/* Replaces the physics parameters of the simulation (all parameter files at once, same as hh_sim_load_xml for helicopter, scenery and
 * simulation). Like the XML files they are applied by the next hh_sim_reset or hh_sim_update_parameters. The mechanics files are not part of
 * the parameter set (hh_sim_load_xml*). */
HH_API hh_result hh_sim_set_parameters(hh_sim* sim, const void* params, uint32_t params_size);
/* The parameters the simulation is set up with (the files and parameter sets loaded so far, user units, calculated parameters filled in). */
HH_API hh_result hh_sim_get_parameters(hh_sim* sim, void* params, uint32_t params_size);

/* Live tuning: applies the parameter files loaded since the last reset (hh_sim_load_xml*) to the RUNNING simulation. Nothing is reset: state,
 * rotor filters, controller integrators, servo positions and contact memory stay; masses, inertia, rotor, drivetrain, controller gains,
 * aerodynamics and collision parameters are recompiled and take effect with the next step. Safe while the physics thread runs.
 * HH_ERROR_MODEL: the parameters are invalid (nothing changed, see hh_sim_get_message); HH_ERROR_INVALID_STATE: no model yet, or the rotor
 * system changed (tandem / BEMT / rotor exists), which needs hh_sim_reset. */
HH_API hh_result hh_sim_update_parameters(hh_sim* sim);

/* Ground mesh in the right handed world frame (y up): vertex_count * 3 floats and index_count indices (three per triangle). The data is
 * copied. Replacing the mesh while the physics thread runs is possible but takes the physics mutex (not real time safe). */
HH_API hh_result hh_sim_set_ground_mesh(hh_sim* sim, const float* vertices_xyz, uint32_t vertex_count, const uint32_t* indices,
                                        uint32_t index_count, uint32_t flags);
HH_API hh_result hh_sim_clear_ground_mesh(hh_sim* sim);

/* Builds the model from the loaded files when needed and places the helicopter. */
HH_API hh_result hh_sim_reset(hh_sim* sim, const hh_reset_params* params);

/* Synchronous stepping. hh_sim_step advances by a variable frame time (fixed steps of options.dt with the frame cut and substep clamp)
 * and returns the number of steps in out_steps (may be null); hh_sim_step_fixed runs exactly one step. out_outputs may be null. */
HH_API hh_result hh_sim_step(hh_sim* sim, double frame_dt, const hh_sim_inputs* inputs, hh_sim_outputs* out_outputs, int32_t* out_steps);
HH_API hh_result hh_sim_step_fixed(hh_sim* sim, const hh_sim_inputs* inputs, hh_sim_outputs* out_outputs);
HH_API hh_result hh_sim_get_outputs(hh_sim* sim, hh_sim_outputs* out_outputs);

/* The complete 4 x 10 BEMT grid of the last step; HH_ERROR_INVALID_STATE (and valid = 0) when the main rotor is not a BEMT rotor. */
HH_API hh_result hh_sim_get_bemt_telemetry(hh_sim* sim, hh_bemt_telemetry* out_telemetry);

/* Physics thread. */
HH_API hh_result hh_sim_thread_start(hh_sim* sim);
HH_API hh_result hh_sim_thread_stop(hh_sim* sim);
HH_API hh_result hh_sim_post_inputs(hh_sim* sim, const hh_sim_inputs* inputs);
/* HH_OK with the newest published state; HH_ERROR_INVALID_STATE while nothing has been published yet. */
HH_API hh_result hh_sim_read_outputs(hh_sim* sim, hh_sim_outputs* out_outputs);

/* Memory layout of the structs of sim_types.h as the C compiler sees it (sizeof and offsetof of every member), for the layout test of the
 * language bindings. Names are "sizeof:<struct>" and "offsetof:<struct>.<member>". */
HH_API int32_t hh_get_layout_count(void);
HH_API hh_result hh_get_layout_entry(int32_t index, const char** out_name, uint64_t* out_value);

#ifdef __cplusplus
}
#endif

#endif /* HOVERHERE_SIM_API_H */
