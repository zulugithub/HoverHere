using System.Collections.Generic;
using System.IO;
using UnityEngine;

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
    //   Helicopter_Model/<id>_Fuselage               fuselage, setups and animation channels
    //   <Rotor>_Model/<id>_<Rotor>                   rotor (exactly one child, Helicopter_Rotor uses GetChild(0) and GetChild(1))
    //   Motor_Model/<id>_Motor, Maingear_Model/<id>_Maingear
    //   <Rotor>_Mechanics_Model/<id>_<Rotor>_<Part>  one node per mechanics part, plus <id>_<Rotor>_Mechanics_Fixed / _Mechanics_Rotating
    // Existing containers of the scene model are kept with their components (rotor trigger boxes, ...); their old geometry goes into an
    // inactive holder and comes back with Restore(). Pack nodes without a place yet (blur geometry) stay in the inactive Pack_Source.
    // ##################################################################################
    public sealed class HelicopterPackSlot
    {
        public const string holder_name = "Scene_Model_Replaced_By_Pack";
        public const string source_name = "Pack_Source";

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

        private HelicopterPackSlot(LoadedHelicopterPack pack, Transform slot)
        {
            Pack = pack;
            Slot = slot;
        }



        // ##################################################################################
        // build the compatibility hierarchy in the slot
        // ##################################################################################
        public static HelicopterPackSlot Apply(LoadedHelicopterPack pack, Transform slot, HelicopterPackRestPoses rest)
        {
            var result = new HelicopterPackSlot(pack, slot);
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

            // fuselage with the objects of all setups and channels (the setup decides what is visible)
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
            foreach (PackChannel channel in Pack.Manifest.channels)
                channel.roots.ForEach(Add);
            if (fuselage.Count > 0)
                Bind("Helicopter_Model", id + "_Fuselage", null, null, null, fuselage);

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
        private void Bind(string container_name, string wrapper_name, Vector3? rest_position, Quaternion? rest_rotation, Transform pivot, List<Transform> nodes)
        {
            Transform container = Container(container_name, rest_position, rest_rotation, pivot, out Pose saved);
            Transform wrapper = New_Node(wrapper_name, container);
            foreach (Transform node in nodes)
                node.SetParent(wrapper, true);
            container.SetLocalPositionAndRotation(saved.position, saved.rotation);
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
            }
            container.SetLocalPositionAndRotation(saved.position, saved.rotation);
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
                var children = new List<Transform>();
                for (int i = 0; i < container.childCount; i++)
                    children.Add(container.GetChild(i));
                for (int i = 0; i < children.Count; i++)
                {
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
            Pack.Dispose();
        }
        // ##################################################################################
    }
}
