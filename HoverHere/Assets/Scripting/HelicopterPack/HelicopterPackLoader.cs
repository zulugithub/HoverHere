using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;

namespace HoverHere.HelicopterPack
{
    // ##################################################################################
    // A loaded helicopter pack: manifest, root GameObject and the glTF import that owns the meshes, materials and textures.
    //   Root   helicopter frame of the scripts: +X forward, +Y up, +Z left (HELICOPTER_PACK_SPEC.md, chapter 4)
    //   Model  the glTF scene below the axis compensation and the <scale> of the manifest
    // ##################################################################################
    public sealed class LoadedHelicopterPack : IDisposable
    {
        public HelicopterPackManifest Manifest { get; }
        public string Folder { get; }
        public GameObject Root { get; private set; }
        public Transform Model { get; }

        private GltfImport gltf;
        private readonly Dictionary<string, Transform> nodes = new Dictionary<string, Transform>();

        internal LoadedHelicopterPack(HelicopterPackManifest manifest, string folder, GameObject root, Transform model, GltfImport gltf)
        {
            Manifest = manifest;
            Folder = folder;
            Root = root;
            Model = model;
            this.gltf = gltf;

            // node names are unique in Blender, the first one wins if a name occurs twice
            foreach (Transform node in model.GetComponentsInChildren<Transform>(true))
            {
                if (node != model && !nodes.ContainsKey(node.name))
                    nodes.Add(node.name, node);
            }
        }

        public int Node_Count => nodes.Count;

        /// <summary>The glTF node with this (Blender object) name, null if there is none.</summary>
        public Transform Node(string node_name)
        {
            return node_name != null && nodes.TryGetValue(node_name, out Transform node) ? node : null;
        }

        /// <summary>Node names the manifest refers to that are missing in the glTF scene (empty for a consistent pack).</summary>
        public List<string> Missing_Nodes()
        {
            var missing = new List<string>();
            void Check(string node_name)
            {
                if (!string.IsNullOrEmpty(node_name) && Node(node_name) == null && !missing.Contains(node_name))
                    missing.Add(node_name);
            }
            foreach (PackGroup group in Manifest.groups)
            {
                Check(group.origin);
                group.roots.ForEach(Check);
                group.fixed_parts.ForEach(Check);
                group.rotating_parts.ForEach(Check);
                group.low_rpm.ForEach(Check);
            }
            foreach (PackSetup setup in Manifest.setups)
                setup.roots.ForEach(Check);
            foreach (PackChannel channel in Manifest.channels)
                channel.roots.ForEach(Check);
            foreach (PackAnchor anchor in Manifest.anchors)
                Check(anchor.node);
            foreach (PackLight light in Manifest.lights)
                Check(light.node);
            return missing;
        }

        /// <summary>
        /// Shows the objects of one setup: the roots of all other setups and the channels that are not part of this setup are hidden
        /// (a node shared by several setups, e.g. the canopy of setups 000-002, stays visible).
        /// </summary>
        public void Show_Setup(string setup_id)
        {
            PackSetup active = Manifest.setups.Find(s => s.id == setup_id);
            var visible = new HashSet<string>();
            if (active != null)
            {
                visible.UnionWith(active.roots);
                foreach (string channel_id in active.channels)
                {
                    PackChannel channel = Manifest.Channel(channel_id);
                    if (channel != null)
                        visible.UnionWith(channel.roots);
                }
            }

            foreach (PackSetup setup in Manifest.setups)
            {
                foreach (string root_name in setup.roots)
                    Set_Active(root_name, visible.Contains(root_name));
            }
            foreach (PackChannel channel in Manifest.channels)
            {
                foreach (string root_name in channel.roots)
                    Set_Active(root_name, visible.Contains(root_name));
            }
        }

        private void Set_Active(string node_name, bool active)
        {
            Transform node = Node(node_name);
            if (node != null)
                node.gameObject.SetActive(active);
        }

        public void Dispose()
        {
            if (Root != null)
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(Root);
                else
                    UnityEngine.Object.DestroyImmediate(Root);
                Root = null;
            }
            if (gltf != null)
            {
                gltf.Dispose();
                gltf = null;
            }
        }
    }
    // ##################################################################################



    // ##################################################################################
    // Loads a pack folder with glTFast (HELICOPTER_PACK_SPEC.md, chapter 9). Main thread only (Unity objects are created).
    // ##################################################################################
    public static class HelicopterPackLoader
    {
        // glTFast converts the right handed glTF into Unity by mirroring the x axis: the helicopter (glTF: +X forward, +Y up, -Z left)
        // arrives with -X forward and -Z left. A half turn about y gives the helicopter frame of the scripts (+X forward, +Y up, +Z left). [V1]
        public static readonly Quaternion axis_compensation = Quaternion.Euler(0f, 180f, 0f);

        public static async Task<LoadedHelicopterPack> Load_Async(string pack_folder, Transform parent, CancellationToken cancellation_token = default)
        {
            HelicopterPackManifest manifest = HelicopterPackManifest.Load(HelicopterPackLocator.Manifest_Path(pack_folder));
            string model_path = Path.GetFullPath(Path.Combine(pack_folder, manifest.model));
            if (!File.Exists(model_path))
                throw new FileNotFoundException("The model of the helicopter pack is missing", model_path);

            var gltf = new GltfImport();
            GameObject root = null;
            try
            {
                var import_settings = new ImportSettings { AnimationMethod = AnimationMethod.Legacy };
                if (!await gltf.LoadFile(model_path, new Uri(model_path), import_settings, cancellation_token))
                    throw new InvalidDataException(model_path + ": glTFast could not load the file (details in the Console)");

                root = new GameObject(manifest.id);
                root.transform.SetParent(parent, false);
                Transform model = new GameObject("Pack_Model").transform;
                model.SetParent(root.transform, false);
                model.localRotation = axis_compensation;
                model.localScale = Vector3.one * manifest.scale;

                var instantiation_settings = new InstantiationSettings { SceneObjectCreation = SceneObjectCreation.Never };
                var instantiator = new GameObjectInstantiator(gltf, model, null, instantiation_settings);
                if (!await gltf.InstantiateMainSceneAsync(instantiator, cancellation_token))
                    throw new InvalidDataException(model_path + ": glTFast could not instantiate the scene (details in the Console)");

                return new LoadedHelicopterPack(manifest, pack_folder, root, model, gltf);
            }
            catch
            {
                if (root != null)
                    UnityEngine.Object.Destroy(root);
                gltf.Dispose();
                throw;
            }
        }
    }
    // ##################################################################################
}
