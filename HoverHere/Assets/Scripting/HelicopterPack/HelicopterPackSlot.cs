using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using HoverHere.RotorBlur;
using KtxUnity;
using UnityEngine;
using UnityEngine.Networking;
using Object = UnityEngine.Object;

namespace HoverHere.HelicopterPack
{
    /// <summary>
    /// Local poses (frame of the helicopter slot) of the containers that the scripts move, at rotor and motor angle 0: the rotor models and
    /// the mechanics models are placed with posLH / oriLH, Motor_Model and Maingear_Model only turn about their position.
    /// </summary>
    public struct HelicopterPackRestPoses
    {
        public Pose mainrotor;
        public Pose tailrotor;
        public Pose propeller;
        public Quaternion motor_rotation;
        public Quaternion maingear_rotation;
    }



    // ##################################################################################
    // Puts the nodes of a loaded pack into the compatibility hierarchy (HELICOPTER_PACK_SPEC.md, chapter 5.2) of a helicopter slot
    // (Helicopters_Available/<id>), so that Helicopter_Main, Helicopter_Rotor and the mechanics scripts find their objects:
    //   Helicopter_Model/<id>_Fuselage               fuselage, setups and the animation channels (one node per channel, HelicopterPackChannel)
    //   <Rotor>_Model/<id>_<Rotor>                   rotor (exactly one child, Helicopter_Rotor uses GetChild(0) and GetChild(1))
    //   Motor_Model/<id>_Motor, Maingear_Model/<id>_Maingear
    //   <Rotor>_Mechanics_Model/<id>_<Rotor>_<Part>  one node per mechanics part, plus <id>_<Rotor>_Mechanics_Fixed / _Mechanics_Rotating
    //   <Rotor>_Blur                                 RotorBlurController (game template) with the blur meshes and the low-rpm objects of the pack
    // Existing containers of the scene model are kept with their components (rotor trigger boxes, ...); their old geometry goes into an
    // inactive holder and comes back with Restore(). Scene effects without geometry (particle systems, lights while the pack has none)
    // stay in their container. The scene model's <Rotor>_Blur is replaced as a whole and also waits in the holder. Pack lights get the
    // game values and the Blinking / Landing_Lights scripts; pack sounds replace the scene's audio sources; pack strike boxes replace
    // the boxes of the scene containers.
    // ##################################################################################
    public sealed class HelicopterPackSlot
    {
        public const string holder_name = "Scene_Model_Replaced_By_Pack";
        public const string source_name = "Pack_Source";
        public const string blur_template = "HelicopterPack/Rotor_Blur"; // Resources: RotorBlurController with the blur materials
        // RotorBlurController was tuned with blur meshes imported by UnityGLTF (glTF z mirrored, identity transforms below the blur root); it
        // applies flapping tilt, cone and pitch in the frame of these meshes. glTFast mirrors x instead: the same mesh turned by 180 deg about
        // the shaft (+Y of the blur root). This turn restores the frame the controller expects (the blur content moves by half a revolution).
        public static readonly Quaternion blur_frame_correction = Quaternion.Euler(0f, 180f, 0f);
        // The blur meshes are placed relative to Empty_<Rotor>_Blur (else Empty_<Rotor>), not to the rest pose of the rotor: the blur root axes are
        // the axes of that empty turned by this fixed rotation (the empty's Blender Y, the shaft, becomes the blur root's +Y; same as the q_ref of
        // oriLH). The meshes keep their pose in that frame whatever it is (see Bake_Rotation), only the +Y of the empty is the axis they spin about.
        public static readonly Quaternion blur_empty_frame = Quaternion.Euler(-90f, 0f, 0f) * Quaternion.Euler(0f, -180f, 0f);
        private static readonly string[] blur_mesh_names = { "Rotor_Blade", "Rotor_Blade_Bound", "Rotor_Hub", "Rotor_Hub_Bound" };

        // The old mechanics parts were exported in the frame of their axes empty, Blender (x, y, z) -> Unity (x, y, -z); glTF and glTFast give
        // (-x, z, -y). The node the scripts move is therefore the axes empty turned by this fixed rotation (180 deg about (0, 1, -1)).
        public static readonly Quaternion part_frame_correction = Quaternion.LookRotation(new Vector3(0f, -1f, 0f), new Vector3(0f, 0f, -1f));

        private static readonly (string role, string container, string rotor, string prefix)[] mechanics_groups =
        {
            ("mainrotor_mechanics", "Mainrotor_Mechanics_Model", "Mainrotor", "MR_"),
            ("tailrotor_mechanics", "Tailrotor_Mechanics_Model", "Tailrotor", "TR_"),
        };

        public LoadedHelicopterPack Pack { get; }
        public Transform Slot { get; }

        private Transform holder;
        private readonly List<(Transform node, Transform parent, int index)> moved = new List<(Transform, Transform, int)>();
        private readonly List<GameObject> created = new List<GameObject>();
        private readonly List<Mesh> baked_meshes = new List<Mesh>();
        private readonly Dictionary<string, Transform> part_of_axes_empty = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Vector3> part_rest_position = new Dictionary<string, Vector3>(); // mechanics parts, frame of the slot

        /// <summary>Audio sources of the pack by role (motor, mainrotor, tailrotor, propeller, servo_0 ... servo_3); empty if the pack has no sounds.</summary>
        public Dictionary<string, AudioSource> Audio_Sources { get; } = new Dictionary<string, AudioSource>();

        private HelicopterPackSlot(LoadedHelicopterPack pack, Transform slot)
        {
            Pack = pack;
            Slot = slot;
        }



        // ##################################################################################
        // build the compatibility hierarchy in the slot
        // ##################################################################################
        public static HelicopterPackSlot Apply(LoadedHelicopterPack pack, Transform slot, HelicopterPackRestPoses rest, SetupTextures preloaded = null)
        {
            var result = new HelicopterPackSlot(pack, slot) { preloaded = preloaded };
            try
            {
                result.Build(rest);
            }
            catch
            {
                result.Restore(); // the scene model gets its geometry back, the pack is disposed
                throw;
            }
            return result;
        }

        private void Build(HelicopterPackRestPoses rest)
        {
            string id = Pack.Manifest.id;

            // the glTF scene in the frame of the slot
            Transform source = Pack.Root.transform;
            source.name = source_name;
            source.SetParent(Slot, false);
            source.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            source.localScale = Vector3.one;

            holder = new GameObject(holder_name).transform;
            holder.SetParent(Slot, false);
            holder.gameObject.SetActive(false);

            // before the blur controllers put their own material copies on the low-rpm objects
            canopy_materials = Find_Canopy_Materials(Pack);

            // animation channels: their roots move into channel nodes while the glTF hierarchy is untouched (the clip paths start there)
            var channel_nodes = Prepare_Channels();

            // fuselage with the objects of all setups (the setup decides what is visible) and the animation channels
            var fuselage = new List<Transform>();
            var seen = new HashSet<string>();
            void Add(string node_name)
            {
                Transform node = Pack.Node(node_name);
                if (node != null && seen.Add(node_name))
                    fuselage.Add(node);
            }
            PackGroup fuselage_group = Pack.Manifest.Group("fuselage");
            if (fuselage_group != null)
                fuselage_group.roots.ForEach(Add);
            foreach (PackSetup setup in Pack.Manifest.setups)
                setup.roots.ForEach(Add);
            if (fuselage.Count > 0 || channel_nodes.Count > 0)
            {
                Transform fuselage_wrapper = Bind("Helicopter_Model", id + "_Fuselage", null, null, null, fuselage);
                Bind_Channels(channel_nodes, fuselage_wrapper);
            }

            Bind_Group("mainrotor", "Mainrotor_Model", id + "_Mainrotor", rest.mainrotor.position, rest.mainrotor.rotation);
            Bind_Group("tailrotor", "Tailrotor_Model", id + "_Tailrotor", rest.tailrotor.position, rest.tailrotor.rotation);
            Bind_Group("propeller", "Propeller_Model", id + "_Propeller", rest.propeller.position, rest.propeller.rotation);
            Bind_Group("motor", "Motor_Model", id + "_Motor", null, rest.motor_rotation);
            Bind_Group("maingear", "Maingear_Model", id + "_Maingear", null, rest.maingear_rotation);

            foreach ((string role, string container, string rotor, string prefix) in mechanics_groups)
            {
                Pose pose = rotor == "Mainrotor" ? rest.mainrotor : rest.tailrotor;
                Bind_Mechanics(role, container, id + "_" + rotor + "_", prefix, pose);
            }

            // after the mechanics: the low-rpm objects are mechanics parts
            Bind_Blur("mainrotor_blur", "Mainrotor_Blur", rest.mainrotor);
            Bind_Blur("tailrotor_blur", "Tailrotor_Blur", rest.tailrotor);
            Bind_Blur("propeller_blur", "Propeller_Blur", rest.propeller);

            Setup_Lights();
            Setup_Effects();
            Setup_Audio(rest);
            Setup_Strike_Boxes();

            source.gameObject.SetActive(false);
        }

        private void Bind_Group(string role, string container_name, string wrapper_name, Vector3? rest_position, Quaternion? rest_rotation)
        {
            PackGroup group = Pack.Manifest.Group(role);
            if (group == null)
                return;
            var nodes = new List<Transform>();
            foreach (string root_name in group.roots)
            {
                Transform node = Pack.Node(root_name);
                if (node != null)
                    nodes.Add(node);
            }
            if (nodes.Count > 0)
                Bind(container_name, wrapper_name, rest_position, rest_rotation, Pack.Node(group.origin), nodes);
        }

        /// <summary>
        /// Container (scene model's or new) with one wrapper child that takes the nodes. The nodes keep their place: they are re-parented while
        /// the container is in its rest pose (the scripts move the container from that pose).
        /// </summary>
        private Transform Bind(string container_name, string wrapper_name, Vector3? rest_position, Quaternion? rest_rotation, Transform pivot, List<Transform> nodes)
        {
            Transform container = Container(container_name, rest_position, rest_rotation, pivot, out Pose saved);
            Transform wrapper = New_Node(wrapper_name, container);
            wrapper.SetAsFirstSibling(); // the scripts use GetChild(0); kept scene effects follow it
            foreach (Transform node in nodes)
                node.SetParent(wrapper, true);
            container.SetLocalPositionAndRotation(saved.position, saved.rotation);
            return wrapper;
        }

        private void Bind_Mechanics(string role, string container_name, string part_prefix, string prefix, Pose rest)
        {
            PackGroup group = Pack.Manifest.Group(role);
            if (group == null)
                return;

            Transform container = Container(container_name, rest.position, rest.rotation, null, out Pose saved);
            Transform fixed_parts = New_Node(part_prefix + "Mechanics_Fixed", container);
            Transform rotating_parts = New_Node(part_prefix + "Mechanics_Rotating", container);

            foreach (string root_name in group.roots)
            {
                Transform node = Pack.Node(root_name);
                if (node == null)
                    continue;
                if (group.rotating_parts.Contains(root_name))
                {
                    node.SetParent(rotating_parts, true);
                    continue;
                }
                if (group.fixed_parts.Contains(root_name) || !root_name.StartsWith(prefix + "Empty_Axes_"))
                {
                    node.SetParent(fixed_parts, true);
                    continue;
                }

                // axes empty: its mesh child names the part (MR_Servoarm_B0A0 -> <id>_Mainrotor_Servoarm_B0A0)
                var children = new List<Transform>();
                foreach (Transform child in node)
                    children.Add(child);
                Transform named = children.Find(c => c.name.StartsWith(prefix));
                if (named == null)
                    continue;
                Transform part = New_Node(part_prefix + named.name.Substring(prefix.Length), container);
                part.SetPositionAndRotation(node.position, node.rotation * part_frame_correction);
                foreach (Transform child in children)
                    child.SetParent(part, true);
                part_of_axes_empty[root_name] = part;
                part_rest_position[part.name] = Slot.InverseTransformPoint(part.position);
            }
            container.SetLocalPositionAndRotation(saved.position, saved.rotation);
        }

        /// <summary>
        /// Replaces the scene model's &lt;Rotor&gt;_Blur by a RotorBlurController from the game template with the blur meshes of the pack.
        /// The controller is configured in the inactive holder; Awake/Initialize run when it is put into the slot.
        /// </summary>
        private void Bind_Blur(string role, string blur_name, Pose rest)
        {
            PackGroup group = Pack.Manifest.Group(role);
            if (group == null)
                return;
            RotorBlurController template = Resources.Load<RotorBlurController>(blur_template);
            if (template == null)
                throw new InvalidOperationException("Resources/" + blur_template + " is missing");

            Transform scene_blur = Slot.Find(blur_name);
            int index = scene_blur != null ? scene_blur.GetSiblingIndex() : Slot.childCount;
            if (scene_blur != null)
            {
                moved.Add((scene_blur, Slot, index));
                scene_blur.SetParent(holder, false);
            }

            RotorBlurController blur = Object.Instantiate(template, holder, false);
            blur.name = blur_name;
            created.Add(blur.gameObject);
            blur.transform.SetLocalPositionAndRotation(rest.position, rest.rotation); // the holder has the frame of the slot

            // frame of the blur meshes: the axes of Empty_<Rotor>_Blur (else Empty_<Rotor>), without that empty the rest pose of the rotor
            Transform frame_empty = Pack.Node(group.origin);
            if (frame_empty == null)
            {
                PackGroup rotor_group = Pack.Manifest.Group(role.Substring(0, role.Length - "_blur".Length));
                frame_empty = rotor_group != null ? Pack.Node(rotor_group.origin) : null;
            }
            Vector3 frame_position = frame_empty != null ? frame_empty.position : blur.transform.position;
            Quaternion frame_inverse = Quaternion.Inverse(frame_empty != null ? frame_empty.rotation * blur_empty_frame : blur.transform.rotation);

            // the controller finds its meshes by name: Rotor_Blade, Rotor_Blade_Bound, Rotor_Hub, Rotor_Hub_Bound (".001" of Blender dropped)
            foreach (string root_name in group.roots)
            {
                Transform root = Pack.Node(root_name);
                if (root == null)
                    continue;
                var nodes = new List<Transform>();
                if (root_name == group.origin)
                    foreach (Transform child in root)
                        nodes.Add(child);
                else
                    nodes.Add(root);
                foreach (Transform node in nodes)
                {
                    string mesh_name = Base_Name(node.name);
                    node.SetParent(blur.transform, true); // keeps the scale
                    Quaternion relative = frame_inverse * node.rotation; // pose of the mesh in the frame of the empty
                    Quaternion local_rotation = blur_frame_correction * relative;
                    // the controller turns the mesh about its own +Y: a mesh posed otherwise gets its pose baked into the vertices instead
                    if (Array.IndexOf(blur_mesh_names, mesh_name) >= 0 && Quaternion.Angle(local_rotation, Quaternion.identity) > 0.01f && Bake_Rotation(node, local_rotation))
                        local_rotation = Quaternion.identity;
                    node.SetLocalPositionAndRotation(blur_frame_correction * (frame_inverse * (node.position - frame_position)), local_rotation);
                    node.name = mesh_name;
                }
            }

            var low_rpm = new List<GameObject>();
            foreach (string node_name in group.low_rpm)
            {
                Transform node = part_of_axes_empty.TryGetValue(node_name, out Transform part) ? part : Pack.Node(node_name);
                if (node != null)
                    low_rpm.Add(node.gameObject);
            }
            blur.SetLowRpmObjects(low_rpm);
            if (low_rpm.Exists(Uses_Canopy_Material))
                blurs_with_canopy_material.Add((blur, low_rpm));

            blur.transform.SetParent(Slot, false);
            blur.transform.SetSiblingIndex(Mathf.Min(index, Slot.childCount - 1));
        }

        /// <summary>Replaces the mesh of the node by a copy turned by the rotation, so that the node itself needs no rotation (false: not possible).</summary>
        private bool Bake_Rotation(Transform node, Quaternion rotation)
        {
            MeshFilter filter = node.GetComponent<MeshFilter>();
            Mesh source = filter != null ? filter.sharedMesh : null;
            if (source == null)
                return false;
            if (!source.isReadable)
            {
                Debug.LogWarning("[HelicopterPack] " + node.name + ": mesh is not readable, its pose in the blur frame is not baked", node);
                return false;
            }
            Mesh mesh = Object.Instantiate(source);
            mesh.name = source.name;
            Vector3[] vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
                vertices[i] = rotation * vertices[i];
            mesh.vertices = vertices;
            Vector3[] normals = mesh.normals;
            if (normals.Length > 0)
            {
                for (int i = 0; i < normals.Length; i++)
                    normals[i] = rotation * normals[i];
                mesh.normals = normals;
            }
            Vector4[] tangents = mesh.tangents;
            if (tangents.Length > 0)
            {
                for (int i = 0; i < tangents.Length; i++)
                {
                    Vector3 tangent = rotation * new Vector3(tangents[i].x, tangents[i].y, tangents[i].z);
                    tangents[i] = new Vector4(tangent.x, tangent.y, tangent.z, tangents[i].w);
                }
                mesh.tangents = tangents;
            }
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
            baked_meshes.Add(mesh);
            return true;
        }

        /// <summary>Name without Blender's duplicate suffix: "Rotor_Blade.001" -> "Rotor_Blade".</summary>
        private static string Base_Name(string node_name)
        {
            int dot = node_name.LastIndexOf('.');
            if (dot <= 0 || dot == node_name.Length - 1)
                return node_name;
            for (int i = dot + 1; i < node_name.Length; i++)
            {
                if (!char.IsDigit(node_name[i]))
                    return node_name;
            }
            return node_name.Substring(0, dot);
        }

        /// <summary>The container of the scene model (its old children go into the holder) or a new one; it is put into its rest pose.</summary>
        private Transform Container(string container_name, Vector3? rest_position, Quaternion? rest_rotation, Transform pivot, out Pose saved)
        {
            Transform container = Slot.Find(container_name);
            if (container == null)
            {
                container = New_Node(container_name, Slot);
                // a new container turns about the origin empty of its group
                if (rest_position == null && pivot != null)
                    container.localPosition = Slot.InverseTransformPoint(pivot.position);
            }
            else
            {
                // effects of the scene model stay while the pack brings none of its own: lights, particle systems (hh_fx)
                bool keep_lights = Pack.Manifest.lights.Count == 0;
                bool keep_particles = !Pack.Manifest.anchors.Exists(a => a.Property("hh_fx") != null);
                var children = new List<Transform>();
                for (int i = 0; i < container.childCount; i++)
                    children.Add(container.GetChild(i));
                for (int i = 0; i < children.Count; i++)
                {
                    if (Is_Scene_Effect(children[i], keep_lights, keep_particles))
                        continue;
                    moved.Add((children[i], container, i));
                    children[i].SetParent(holder, false);
                }
            }

            saved = new Pose(container.localPosition, container.localRotation);
            container.SetLocalPositionAndRotation(rest_position ?? container.localPosition, rest_rotation ?? container.localRotation);
            return container;
        }

        private Transform New_Node(string node_name, Transform parent)
        {
            var node = new GameObject(node_name);
            node.transform.SetParent(parent, false);
            created.Add(node);
            return node.transform;
        }

        /// <summary>Lights and particle systems of the scene model without geometry (each kind only while the pack has none of its own).</summary>
        private static bool Is_Scene_Effect(Transform node, bool keep_lights, bool keep_particles)
        {
            if (node.GetComponentInChildren<MeshRenderer>(true) != null || node.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
                return false;
            if (node.GetComponentInChildren<ParticleSystem>(true) != null)
                return keep_particles;
            return keep_lights && node.GetComponentInChildren<Light>(true) != null;
        }
        // ##################################################################################



        // ##################################################################################
        // Lights of the pack (Blender lights with hh_light, manifest <lights>). glTFast creates the Light (on the node, for spot lights on a
        // child "<node>_Orientation"); the game values come from the custom properties hh_light_range / hh_light_intensity (Unity units, the
        // scene lights are small glow lights that a physical light unit cannot describe) or from defaults per role. A light in a mirrored
        // channel exists twice; the mirrored copy gets hh_light_color_mirrored (linear like the Blender colour), if set.
        // ##################################################################################
        private static readonly Dictionary<string, (float range, float intensity)> light_defaults = new Dictionary<string, (float, float)>
        {
            { "position_blinking", (0.02f, 300f) },
            { "landing", (0.013f, 100f) },
            { "landing_spot", (10f, 7f) },
        };

        private void Setup_Lights()
        {
            foreach (PackLight pack_light in Pack.Manifest.lights)
            {
                List<Transform> instances = Pack.Instances(pack_light.node);
                PackAnchor anchor = Pack.Manifest.anchors.Find(a => a.node == pack_light.node);
                Color? mirrored_color = Anchor_Color(anchor, "hh_light_color_mirrored");
                for (int i = 0; i < instances.Count; i++)
                {
                    Light light = instances[i].GetComponentInChildren<Light>(true);
                    if (light == null)
                    {
                        Debug.LogWarning("[HelicopterPack] " + Pack.Manifest.id + ": light " + pack_light.node + " has no Light component");
                        break;
                    }
                    if (i > 0 && mirrored_color.HasValue)
                        light.color = mirrored_color.Value.gamma; // as glTFast does with the colour of the Blender light
                    Setup_Light(light, pack_light, anchor);
                }
            }
        }

        private void Setup_Light(Light light, PackLight pack_light, PackAnchor anchor)
        {
            string key = pack_light.role == "landing" && light.type == LightType.Spot ? "landing_spot" : pack_light.role;
            (float range, float intensity) defaults = light_defaults.TryGetValue(key ?? "", out var found) ? found : (light.range, light.intensity);
            light.range = Anchor_Float(anchor, "hh_light_range", defaults.range);
            light.intensity = Anchor_Float(anchor, "hh_light_intensity", defaults.intensity);
            light.shadows = LightShadows.None;

            if (pack_light.role == "position_blinking")
                light.gameObject.AddComponent<Blinking>();
            else if (pack_light.role == "landing")
                light.gameObject.AddComponent<Landing_Lights>();
            else
                Debug.LogWarning("[HelicopterPack] " + Pack.Manifest.id + ": light " + pack_light.node + " has no valid hh_light (position_blinking, landing)");
        }

        private static float Anchor_Float(PackAnchor anchor, string key, float fallback)
        {
            string text = anchor != null ? anchor.Property(key) : null;
            return text != null && float.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float value) ? value : fallback;
        }

        /// <summary>Colour property "r g b" (as the exporter writes arrays), null if missing or invalid.</summary>
        private static Color? Anchor_Color(PackAnchor anchor, string key)
        {
            string text = anchor != null ? anchor.Property(key) : null;
            if (text == null)
                return null;
            string[] parts = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var rgb = new float[3];
            if (parts.Length != 3)
                return null;
            for (int i = 0; i < 3; i++)
            {
                if (!float.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out rgb[i]))
                    return null;
            }
            return new Color(rgb[0], rgb[1], rgb[2]);
        }
        // ##################################################################################



        // ##################################################################################
        // Effects of the game (Resources/HelicopterPack/Effects/<hh_fx>, HELICOPTER_PACK_SPEC.md chapter 5.11) at the hh_fx empties, also in
        // mirrored channels. A prefab is made for a unit empty in Unity metres: +Y of the Blender empty (local -z after glTFast) is the flow
        // direction, the empty's scale (with the pack scale) sizes it, so its particle systems use the scaling mode Hierarchy.
        // An effect with hh_fx_trigger = booster is off until the booster is switched on (Set_Booster).
        // ##################################################################################
        public const string effects_folder = "HelicopterPack/Effects/";
        public const string booster_trigger = "booster";

        private readonly List<GameObject> booster_effects = new List<GameObject>();

        private void Setup_Effects()
        {
            foreach (PackAnchor anchor in Pack.Manifest.anchors)
            {
                string fx = anchor.Property("hh_fx");
                if (fx == null)
                    continue;
                var prefab = Resources.Load<GameObject>(effects_folder + fx);
                if (prefab == null)
                {
                    Debug.LogWarning("[HelicopterPack] " + Pack.Manifest.id + ": no effect \"" + fx + "\" in the game (hh_fx of " + anchor.node + ")");
                    continue;
                }
                string trigger = anchor.Property("hh_fx_trigger");
                if (trigger != null && trigger != booster_trigger)
                    Debug.LogWarning("[HelicopterPack] " + Pack.Manifest.id + ": unknown hh_fx_trigger \"" + trigger + "\" of " + anchor.node + " (the effect is always on)");
                foreach (Transform node in Pack.Instances(anchor.node))
                {
                    GameObject effect = Object.Instantiate(prefab, node, false);
                    created.Add(effect);
                    if (trigger == booster_trigger)
                    {
                        effect.SetActive(false);
                        booster_effects.Add(effect);
                    }
                }
            }
        }

        /// <summary>Switches the effects with hh_fx_trigger = booster (up arrow on, left / right arrow off).</summary>
        public void Set_Booster(bool on)
        {
            foreach (GameObject effect in booster_effects)
            {
                if (effect != null)
                    effect.SetActive(on);
            }
        }
        // ##################################################################################



        // ##################################################################################
        // Sounds of the pack (audio/<id>_<role>.wav|ogg, HELICOPTER_PACK_SPEC.md chapter 5.3). The scripts look the sources up by name below the
        // slot; motor and servos (with mechanics) without null check, so these are always created. Place: hh_audio empty (several: their
        // middle), else Empty_Motor, the rotor position, the servo arm. Pitch and volume come from the scripts, the 3D settings from the
        // helicopter parameters. A pack without a motor (or servo) sound gets a silent source. The booster sounds (Airwolf) go below a new
        // node Booster, where Helicopter_Main looks for them; they only play while the booster is on.
        // ##################################################################################
        private static readonly (string role, string object_name, int priority)[] audio_roles =
        {
            ("motor", "Audio Source Motor", 128),
            ("mainrotor", "Audio Source Mainrotor", 128),
            ("tailrotor", "Audio Source Tailrotor", 128),
            ("propeller", "Audio Source Propeller", 128),
            ("servo_0", "Audio Source Servo 0", 84),
            ("servo_1", "Audio Source Servo 1", 84),
            ("servo_2", "Audio Source Servo 2", 84),
            ("servo_3", "Audio Source Servo 3", 84),
            ("booster", "Audio Source Booster", 128),
            ("booster_continuous", "Audio Source Booster Continous", 128), // the object name of the scene models
        };
        // former spelling of the scene models, accepted as hh_audio and in the file name
        private static readonly Dictionary<string, string> audio_role_aliases = new Dictionary<string, string> { { "booster_continous", "booster_continuous" } };
        public const string booster_node_name = "Booster";

        private static bool Is_Booster_Role(string role)
        {
            return role == "booster" || role == "booster_continuous";
        }

        private static string Audio_Role(PackAnchor anchor)
        {
            string role = anchor.Property("hh_audio");
            return role != null && audio_role_aliases.TryGetValue(role, out string canonical) ? canonical : role;
        }

        private void Setup_Audio(HelicopterPackRestPoses rest)
        {
            Transform booster = Setup_Booster_Node();

            var scene_sources = new List<(Transform node, int index)>();
            for (int i = 0; i < Slot.childCount; i++)
            {
                Transform child = Slot.GetChild(i);
                if (child.name.StartsWith("Audio Source ") && child.GetComponent<AudioSource>() != null)
                    scene_sources.Add((child, i));
            }
            foreach ((Transform node, int index) in scene_sources)
            {
                moved.Add((node, Slot, index));
                node.SetParent(holder, false);
            }

            string id = Pack.Manifest.id;
            bool mechanics = Pack.Manifest.Group("mainrotor_mechanics") != null;
            foreach ((string role, string object_name, int priority) in audio_roles)
            {
                bool booster_role = Is_Booster_Role(role);
                if (booster_role && booster == null)
                    continue;
                List<PackAnchor> anchors = Pack.Manifest.anchors.FindAll(a => Audio_Role(a) == role);
                string anchor_clip = anchors.Count > 0 ? anchors[0].Property("hh_audio_clip") : null;
                AudioClip clip = Pack.Audio_Clip(anchor_clip != null ? Path.GetFileNameWithoutExtension(anchor_clip) : null)
                                 ?? Pack.Audio_Clip(id + "_" + role)
                                 ?? (role.StartsWith("servo_") ? Pack.Audio_Clip(id + "_servo") : null);
                foreach (KeyValuePair<string, string> alias in audio_role_aliases)
                {
                    if (clip == null && alias.Value == role)
                        clip = Pack.Audio_Clip(id + "_" + alias.Key);
                }
                bool required = role == "motor" || (role.StartsWith("servo_") && mechanics);
                if (clip == null && !required)
                    continue;

                var source_object = new GameObject(object_name);
                source_object.SetActive(false); // play on awake starts with the clip
                source_object.transform.SetParent(booster_role ? booster : Slot, false);
                source_object.transform.position = Slot.TransformPoint(Audio_Position(role, anchors, rest, id));
                created.Add(source_object);

                AudioSource source = source_object.AddComponent<AudioSource>();
                source.clip = clip;
                source.loop = role != "booster"; // the booster's ignition sound plays once
                source.playOnAwake = !booster_role; // Helicopter_Main starts the booster sounds
                source.volume = 0f;
                source.dopplerLevel = 0f; // the scripts compute the doppler effect
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.priority = priority;
                source_object.SetActive(true);
                Audio_Sources[role] = source;
            }
        }

        // a pack with a booster (hh_fx_trigger = booster or a booster sound) replaces the scene model's node Booster (afterburners, sounds)
        private Transform Setup_Booster_Node()
        {
            bool has_booster = Pack.Manifest.anchors.Exists(a => a.Property("hh_fx_trigger") == booster_trigger || Is_Booster_Role(Audio_Role(a) ?? ""));
            if (!has_booster)
                return null;
            Transform scene_booster = Slot.Find(booster_node_name);
            if (scene_booster != null)
            {
                moved.Add((scene_booster, Slot, scene_booster.GetSiblingIndex()));
                scene_booster.SetParent(holder, false);
            }
            return New_Node(booster_node_name, Slot);
        }

        private Vector3 Audio_Position(string role, List<PackAnchor> anchors, HelicopterPackRestPoses rest, string id)
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (PackAnchor anchor in anchors)
            {
                Transform anchor_node = Pack.Node(anchor.node);
                if (anchor_node != null)
                {
                    sum += Slot.InverseTransformPoint(anchor_node.position);
                    count++;
                }
            }
            if (count > 0)
                return sum / count;
            switch (role)
            {
                case "motor":
                    PackGroup motor = Pack.Manifest.Group("motor");
                    Transform origin = motor != null ? Pack.Node(motor.origin) : null;
                    return origin != null ? Slot.InverseTransformPoint(origin.position) : Vector3.zero;
                case "mainrotor": return rest.mainrotor.position;
                case "tailrotor": return rest.tailrotor.position;
                case "propeller": return rest.propeller.position;
            }
            string servo_arm = role == "servo_3" ? id + "_Tailrotor_Servoarm_BA" : id + "_Mainrotor_Servoarm_B" + role[6] + "A" + role[6];
            return part_rest_position.TryGetValue(servo_arm, out Vector3 position) ? position : Vector3.zero;
        }
        // ##################################################################################



        // ##################################################################################
        // Strike boxes of the pack (cube empties with hh_collider = rotor_strike / fuselage_strike): trigger box with its own kinematic rigidbody
        // and Helicopter_CollisionDetection, like the boxes of the scene containers (Mainrotor_Model, ...); a rotor box below the rotor empty
        // turns with the rotor. The own box of the scene container above it is switched off (on again with Restore); without boxes in the
        // pack the scene boxes stay.
        // ##################################################################################
        private readonly List<Collider> disabled_colliders = new List<Collider>();

        private void Setup_Strike_Boxes()
        {
            foreach (PackAnchor anchor in Pack.Manifest.anchors)
            {
                string kind = anchor.Property("hh_collider");
                if (kind != "rotor_strike" && kind != "fuselage_strike")
                    continue;
                Transform node = Pack.Node(anchor.node);
                if (node == null)
                    continue;

                BoxCollider box = node.gameObject.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = Vector3.zero;
                box.size = Vector3.one * Anchor_Float(anchor, "hh_collider_size", 2f);
                Rigidbody body = node.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                node.gameObject.AddComponent<Helicopter_CollisionDetection>();

                Transform container = node;
                while (container.parent != null && container.parent != Slot)
                    container = container.parent;
                foreach (Collider collider in container.GetComponents<Collider>())
                {
                    if (collider.enabled)
                    {
                        collider.enabled = false;
                        disabled_colliders.Add(collider);
                    }
                }
            }
        }
        // ##################################################################################



        // ##################################################################################
        // Animation channels (HELICOPTER_PACK_SPEC.md chapter 5.6): one node per channel below the fuselage, in the frame of the glTF model,
        // with the channel's roots below it, so that the curve paths of the clips (top glTF node/...) resolve from the node, which carries a
        // HelicopterPackChannel with the legacy Animation. A mirrored channel (gear_right) is a copy of its source node mirrored at the
        // Blender XZ plane: the glTF model has Blender y as its -z axis, so the copy has the local scale z negated (like the scene's
        // ..._Right Variant prefabs with scale z -1).
        // ##################################################################################
        private readonly Dictionary<string, HelicopterPackChannel> channels = new Dictionary<string, HelicopterPackChannel>();
        private List<PackChannel> shown_channels = new List<PackChannel>();

        /// <summary>Channel nodes (frame of the glTF model) with the roots of the channels; called before any node of the pack is moved.</summary>
        private Dictionary<string, Transform> Prepare_Channels()
        {
            var nodes = new Dictionary<string, Transform>();
            foreach (PackChannel channel in Pack.Manifest.channels)
            {
                if (!string.IsNullOrEmpty(channel.mirror_of))
                    continue;
                Transform node = New_Node(channel.id, Pack.Model);
                foreach (string root_name in channel.roots)
                {
                    Transform root = Pack.Node(root_name);
                    if (root != null)
                        root.SetParent(Path_Node(node, root.parent), true);
                }
                nodes[channel.id] = node;
            }
            return nodes;
        }

        /// <summary>The node below a channel node that stands for the glTF parent of a channel root (a copy of the parent chain).</summary>
        private Transform Path_Node(Transform channel_node, Transform gltf_parent)
        {
            var chain = new List<Transform>();
            for (Transform t = gltf_parent; t != null && t != Pack.Model; t = t.parent)
                chain.Add(t);
            Transform current = channel_node;
            for (int i = chain.Count - 1; i >= 0; i--)
            {
                Transform next = current.Find(chain[i].name);
                if (next == null)
                {
                    next = new GameObject(chain[i].name).transform; // destroyed with its channel node
                    next.SetParent(current, false);
                    next.SetLocalPositionAndRotation(chain[i].localPosition, chain[i].localRotation);
                    next.localScale = chain[i].localScale;
                }
                current = next;
            }
            return current;
        }

        /// <summary>Puts the channel nodes below the fuselage, adds the mirrored copies (before any component is added) and the animations.</summary>
        private void Bind_Channels(Dictionary<string, Transform> nodes, Transform fuselage_wrapper)
        {
            foreach (Transform node in nodes.Values)
                node.SetParent(fuselage_wrapper, true);

            foreach (PackChannel mirror in Pack.Manifest.channels)
            {
                if (string.IsNullOrEmpty(mirror.mirror_of))
                    continue;
                if (!nodes.TryGetValue(mirror.mirror_of, out Transform source) || mirror.mirror_plane != "blender_xz")
                {
                    Debug.LogWarning("[HelicopterPack] " + Pack.Manifest.id + ": mirrored channel " + mirror.id + " (mirror_of " + mirror.mirror_of + ", plane " + mirror.mirror_plane + ") is not supported - skipped");
                    continue;
                }
                Transform copy = Object.Instantiate(source.gameObject, fuselage_wrapper, false).transform;
                Pack.Add_Mirrored_Copy(source, copy);
                copy.name = mirror.id;
                created.Add(copy.gameObject);
                copy.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
                Vector3 scale = source.localScale;
                copy.localScale = new Vector3(scale.x, scale.y, -scale.z);
                nodes[mirror.id] = copy;
            }

            foreach (PackChannel channel in Pack.Manifest.channels)
            {
                if (!nodes.TryGetValue(channel.id, out Transform node))
                    continue;
                PackChannel clip_source = string.IsNullOrEmpty(channel.mirror_of) ? channel : Pack.Manifest.Channel(channel.mirror_of);
                HelicopterPackChannel component = node.gameObject.AddComponent<HelicopterPackChannel>();
                component.Setup(channel, clip_source.clips, Pack.Animation_Clip);
                channels[channel.id] = component;
            }
        }

        /// <summary>Shows the objects and the animation channels of a setup (null: a pack without setups).</summary>
        private void Show_Setup(PackSetup setup)
        {
            if (setup != null)
                Pack.Show_Setup(setup.id);
            shown_channels = Pack.Manifest.Active_Channels(setup);
            foreach (HelicopterPackChannel component in channels.Values)
            {
                if (component != null)
                    component.gameObject.SetActive(shown_channels.Contains(component.Channel));
            }
        }

        /// <summary>The animator of the shown channel with this role (gear_left, gear_right, doors, pilot, ...), null if there is none.</summary>
        public HelicopterAnimator Animator(string role)
        {
            foreach (PackChannel channel in shown_channels)
            {
                if (channel.role == role && channels.TryGetValue(channel.id, out HelicopterPackChannel component) && component != null)
                    return component.Animator;
            }
            return null;
        }
        // ##################################################################################



        // ##################################################################################
        // Setups (HELICOPTER_PACK_SPEC.md chapter 5.4): a setup appears together with its textures - the materials of <canopy_materials>
        // (Canopy_A ... Canopy_F, a Blender suffix ".001" included, also on rotors) get the files of the selected setup
        // (setups/nnn/<id>_Canopy_nnn_<slot>.ktx2 or .png). A slot without a file shows the texture embedded in the GLB. The files are
        // decoded off the main thread when the setup is selected; the previous setup stays visible with its textures until then, and its
        // textures are released afterwards. KTX2 files keep the glTF orientation (top row first), which glTFast shows through a flipped
        // texture transform of the material: setup files and GLB images have to be of the same kind.
        // ##################################################################################
        private static readonly Dictionary<string, (string[] properties, bool linear, bool red_only)> canopy_maps = new Dictionary<string, (string[], bool, bool)>
        {
            { "color", (new[] { "baseColorTexture", "_BaseMap", "_MainTex" }, false, false) },
            { "roughness_metallic", (new[] { "metallicRoughnessTexture", "_MetallicGlossMap" }, true, false) }, // G roughness, B metallic
            { "ao", (new[] { "occlusionTexture", "_OcclusionMap" }, true, true) },
        };
        private static readonly HashSet<string> separate_maps = new HashSet<string> { "roughness", "metallic" }; // packs of exporter < 0.6

        private Dictionary<string, List<Material>> canopy_materials = new Dictionary<string, List<Material>>(); // slot -> materials
        private readonly Dictionary<(Material material, string property), Texture> embedded_textures = new Dictionary<(Material, string), Texture>();
        private readonly List<Texture2D> setup_textures = new List<Texture2D>();
        private readonly List<(RotorBlurController blur, List<GameObject> low_rpm)> blurs_with_canopy_material = new List<(RotorBlurController, List<GameObject>)>();
        private static readonly HashSet<string> reported_maps = new HashSet<string>(); // pack id/map
        private bool reported_orientation;
        private SetupTextures preloaded; // of the first setup, loaded before the slot was built
        private int setup_request;   // only the last requested setup is applied
        private bool setup_shown;    // a setup has been shown (before, all setups of the GLB are visible at once)
        private bool restored;

        /// <summary>The decoded texture files of a setup, not yet on the materials.</summary>
        public sealed class SetupTextures
        {
            public PackSetup Setup { get; }
            internal readonly List<(PackTexture pack_texture, Texture2D texture, bool flipped, string[] properties)> loaded =
                new List<(PackTexture, Texture2D, bool, string[])>();

            internal SetupTextures(PackSetup setup)
            {
                Setup = setup;
            }

            /// <summary>Destroys textures that are not going to be shown.</summary>
            public void Release()
            {
                foreach ((PackTexture _, Texture2D texture, bool _, string[] _) in loaded)
                    Object.Destroy(texture);
                loaded.Clear();
            }
        }

        /// <summary>
        /// Loads the textures of a setup of a pack that is not applied yet (null: a pack without setups). Handed to Apply, they are on
        /// the materials as soon as the helicopter appears.
        /// </summary>
        public static Task<SetupTextures> Load_Setup_Textures_Async(LoadedHelicopterPack pack, PackSetup setup)
        {
            return Load_Setup_Textures_Async(pack, setup, Find_Canopy_Materials(pack));
        }

        private static async Task<SetupTextures> Load_Setup_Textures_Async(LoadedHelicopterPack pack, PackSetup setup,
                                                                           Dictionary<string, List<Material>> materials)
        {
            var result = new SetupTextures(setup);
            if (setup == null)
                return result;
            try
            {
                foreach (PackTexture pack_texture in setup.textures)
                {
                    if (!materials.ContainsKey(pack_texture.slot ?? ""))
                        continue; // no material of this slot in the pack (e.g. the setup's own canopy carries its texture in the GLB)
                    if (!canopy_maps.TryGetValue(pack_texture.map ?? "", out (string[] properties, bool linear, bool red_only) map))
                    {
                        if (reported_maps.Add(pack.Manifest.id + "/" + pack_texture.map))
                            Debug.LogWarning("[HelicopterPack] " + pack.Manifest.id + ": setup texture map '" + pack_texture.map + "' " +
                                             (separate_maps.Contains(pack_texture.map ?? "")
                                                  ? "is written by an older exporter - export the pack again (roughness and metallic become one map 'roughness_metallic')"
                                                  : "is not supported") +
                                             " (" + pack_texture.path + ")");
                        continue;
                    }
                    (Texture2D texture, bool flipped) = await Load_Texture_Async(Path.Combine(pack.Folder, pack_texture.path), map.linear, map.red_only);
                    if (texture != null)
                        result.loaded.Add((pack_texture, texture, flipped, map.properties));
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            return result;
        }

        /// <summary>
        /// Shows a setup (null: a pack without setups): its textures are loaded first (decoded off the main thread, so the T key does not
        /// stall), then the textures, the setup's objects and channels change in one frame and shown is called (the animators of the new
        /// channels); until then the previous setup stays as it is. The first setup of the slot is shown at once, with its textures if they
        /// were preloaded (Apply), else they follow.
        /// </summary>
        public async void Apply_Setup(PackSetup setup, Action shown)
        {
            int request = ++setup_request;
            bool show_later = setup_shown;
            if (!show_later)
            {
                Show_Setup(setup);
                setup_shown = true;
            }

            SetupTextures textures = preloaded;
            preloaded = null;
            if (textures != null && textures.Setup != setup)
            {
                textures.Release();
                textures = null;
            }
            if (textures == null) // preloaded textures are applied without a frame in between
                textures = await Load_Setup_Textures_Async(Pack, setup, canopy_materials);

            if (request != setup_request || restored)
            {
                textures.Release();
                return;
            }

            foreach (KeyValuePair<(Material material, string property), Texture> entry in embedded_textures)
            {
                if (entry.Key.material != null)
                    entry.Key.material.SetTexture(entry.Key.property, entry.Value);
            }
            Release_Setup_Textures();

            foreach ((PackTexture pack_texture, Texture2D texture, bool flipped, string[] properties) in textures.loaded)
            {
                setup_textures.Add(texture);
                foreach (Material material in canopy_materials[pack_texture.slot])
                {
                    string property = Array.Find(properties, material.HasProperty);
                    if (property == null)
                        continue;
                    if (!embedded_textures.TryGetValue((material, property), out Texture embedded))
                        embedded_textures[(material, property)] = embedded = material.GetTexture(property);
                    if (embedded != null)
                    {
                        texture.wrapMode = embedded.wrapMode;
                        texture.filterMode = embedded.filterMode;
                        texture.anisoLevel = embedded.anisoLevel;
                    }
                    if (flipped != material.GetTextureScale(property).y < 0f && !reported_orientation)
                    {
                        reported_orientation = true;
                        Debug.LogWarning("[HelicopterPack] " + Pack.Manifest.id + ": " + pack_texture.path + " and the texture of material " + material.name +
                                         " in the GLB are not of the same kind (KTX2 / PNG): the setup texture is shown upside down - export the pack again");
                    }
                    material.SetTexture(property, texture);
                }
            }
            if (show_later)
            {
                Show_Setup(setup);
                shown?.Invoke();
            }

            // the low-rpm dither materials are copies made by the blur controller: made again from the changed materials
            foreach ((RotorBlurController blur, List<GameObject> low_rpm) in blurs_with_canopy_material)
            {
                if (blur != null)
                    blur.SetLowRpmObjects(low_rpm);
            }
        }

        public void Release_Setup_Textures()
        {
            foreach (Texture2D texture in setup_textures)
            {
                if (texture != null)
                    Object.Destroy(texture);
            }
            setup_textures.Clear();
        }

        /// <summary>Releases the setup textures; textures still being loaded are dropped when they arrive.</summary>
        public void Close()
        {
            restored = true;
            preloaded?.Release();
            preloaded = null;
            Release_Setup_Textures();
        }

        /// <summary>The texture of a setup file and whether it is stored top row first (KTX2), null if it cannot be read.
        /// red_only: a KTX2 map of which only the red channel is used (occlusion) keeps its own format instead of BC7.</summary>
        private static async Task<(Texture2D texture, bool flipped)> Load_Texture_Async(string path, bool linear, bool red_only)
        {
            if (!File.Exists(path))
            {
                Debug.LogWarning("[HelicopterPack] setup texture " + path + " is missing");
                return (null, false);
            }
            string uri = new Uri(Path.GetFullPath(path)).AbsoluteUri;
            if (string.Equals(Path.GetExtension(path), ".ktx2", StringComparison.OrdinalIgnoreCase))
            {
                // KTX for Unity transcodes in a job (BC7 on desktop) and takes the mip chain of the file
                using (UnityWebRequest request = UnityWebRequest.Get(uri))
                {
                    UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                    while (!operation.isDone)
                        await Task.Yield();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogWarning("[HelicopterPack] setup texture " + path + " could not be read: " + request.error);
                        return (null, false);
                    }
                    TextureResult result = await HelicopterPackTextures.Load_Ktx_Async(request.downloadHandler.nativeData, linear, false, red_only);
                    if (result == null || result.errorCode != ErrorCode.Success || result.texture == null)
                    {
                        Debug.LogWarning("[HelicopterPack] setup texture " + path + " could not be decoded: " + (result != null ? result.errorCode.ToString() : "-"));
                        return (null, false);
                    }
                    result.texture.name = Path.GetFileNameWithoutExtension(path);
                    HelicopterPackTextures.Apply_Sampling(result.texture);
                    return (result.texture, result.orientation.IsYFlipped());
                }
            }
            DownloadedTextureParams parameters = DownloadedTextureParams.Default;
            parameters.mipmapChain = true;
            parameters.linearColorSpace = linear;
            parameters.readable = false;
            using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(uri, parameters))
            {
                UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                while (!operation.isDone)
                    await Task.Yield();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("[HelicopterPack] setup texture " + path + " could not be read: " + request.error);
                    return (null, false);
                }
                Texture2D texture = DownloadHandlerTexture.GetContent(request);
                texture.name = Path.GetFileNameWithoutExtension(path);
                HelicopterPackTextures.Apply_Sampling(texture);
                return (texture, false);
            }
        }

        private static Dictionary<string, List<Material>> Find_Canopy_Materials(LoadedHelicopterPack pack)
        {
            var slot_of_material = new Dictionary<string, string>();
            foreach (PackCanopyMaterial canopy in pack.Manifest.canopy_materials)
            {
                if (!string.IsNullOrEmpty(canopy.name))
                    slot_of_material[canopy.name] = canopy.slot;
            }

            var result = new Dictionary<string, List<Material>>();
            foreach (Transform node in pack.All_Nodes)
            {
                Renderer renderer = node.GetComponent<Renderer>();
                if (renderer == null)
                    continue;
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null || !slot_of_material.TryGetValue(material.name, out string slot))
                        continue;
                    if (!result.TryGetValue(slot, out List<Material> materials))
                        result[slot] = materials = new List<Material>();
                    if (!materials.Contains(material))
                        materials.Add(material);
                }
            }
            return result;
        }

        private bool Uses_Canopy_Material(GameObject root)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    foreach (List<Material> materials in canopy_materials.Values)
                    {
                        if (materials.Contains(material))
                            return true;
                    }
                }
            }
            return false;
        }
        // ##################################################################################



        /// <summary>Full path of the mechanics file of a mechanics group ("mainrotor_mechanics"), null if the pack has none.</summary>
        public string Mechanics_File(string role)
        {
            PackGroup group = Pack.Manifest.Group(role);
            if (group == null || string.IsNullOrEmpty(group.mechanics))
                return null;
            string path = Path.Combine(Pack.Folder, group.mechanics);
            return File.Exists(path) ? path : null;
        }



        // ##################################################################################
        // back to the scene model: the old geometry returns, the pack is destroyed
        // ##################################################################################
        public void Restore()
        {
            // detach first: Destroy happens at the end of the frame, the scripts look the objects up at once
            for (int i = created.Count - 1; i >= 0; i--)
            {
                GameObject node = created[i];
                if (node != null)
                {
                    node.transform.SetParent(null, false);
                    node.SetActive(false);
                    Object.Destroy(node);
                }
            }
            created.Clear();
            foreach (Mesh mesh in baked_meshes)
                Object.Destroy(mesh);
            baked_meshes.Clear();
            channels.Clear();
            shown_channels = new List<PackChannel>();
            Audio_Sources.Clear();
            booster_effects.Clear();
            foreach (Collider collider in disabled_colliders)
            {
                if (collider != null)
                    collider.enabled = true;
            }
            disabled_colliders.Clear();

            moved.Sort((a, b) => a.index.CompareTo(b.index));
            foreach ((Transform node, Transform parent, int index) in moved)
            {
                if (node != null && parent != null)
                {
                    node.SetParent(parent, false);
                    node.SetSiblingIndex(index);
                }
            }
            moved.Clear();

            if (holder != null)
            {
                holder.SetParent(null, false);
                Object.Destroy(holder.gameObject);
                holder = null;
            }
            Close();
            Pack.Dispose();
        }
        // ##################################################################################
    }
}
