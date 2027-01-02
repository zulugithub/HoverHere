using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using GLTFast;
using GLTFast.Logging;
using UnityEngine;
using UnityEngine.Networking;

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
        private readonly Dictionary<string, List<Transform>> mirrored_copies = new Dictionary<string, List<Transform>>();
        private readonly Dictionary<string, AudioClip> audio_clips;

        internal LoadedHelicopterPack(HelicopterPackManifest manifest, string folder, GameObject root, Transform model, GltfImport gltf, Dictionary<string, AudioClip> audio_clips)
        {
            Manifest = manifest;
            Folder = folder;
            Root = root;
            Model = model;
            this.gltf = gltf;
            this.audio_clips = audio_clips ?? new Dictionary<string, AudioClip>();

            // node names are unique in Blender, the first one wins if a name occurs twice
            foreach (Transform node in model.GetComponentsInChildren<Transform>(true))
            {
                if (node != model && !nodes.ContainsKey(node.name))
                    nodes.Add(node.name, node);
            }
        }

        public int Node_Count => nodes.Count;

        /// <summary>Durations of the loading steps (HelicopterPackLoader.Load_Async).</summary>
        public PackLoadTimes Load_Times { get; internal set; }

        /// <summary>The textures of the GLB (each once) and the number of its materials.</summary>
        public IEnumerable<Texture2D> Textures
        {
            get
            {
                var seen = new HashSet<Texture2D>();
                for (int i = 0; gltf != null && i < gltf.TextureCount; i++)
                {
                    Texture2D texture = gltf.GetTexture(i);
                    if (texture != null && seen.Add(texture))
                        yield return texture;
                }
            }
        }

        public int Material_Count => gltf != null ? gltf.MaterialCount : 0;

        /// <summary>All nodes of the glTF scene (wherever the compatibility hierarchy has put them).</summary>
        public IEnumerable<Transform> All_Nodes => nodes.Values;

        /// <summary>Number of sounds of the pack (audio/*.wav, *.ogg).</summary>
        public int Audio_Clip_Count => audio_clips.Count;

        /// <summary>Sound of the pack by file name without extension ("Logo600SE_V3_motor"), null if there is none.</summary>
        public AudioClip Audio_Clip(string file_stem)
        {
            return file_stem != null && audio_clips.TryGetValue(file_stem, out AudioClip clip) ? clip : null;
        }

        /// <summary>The glTF node with this (Blender object) name, null if there is none.</summary>
        public Transform Node(string node_name)
        {
            return node_name != null && nodes.TryGetValue(node_name, out Transform node) ? node : null;
        }

        /// <summary>The glTF node with this name and its mirrored copies (the original first); empty if there is no such node.</summary>
        public List<Transform> Instances(string node_name)
        {
            var instances = new List<Transform>();
            Transform node = Node(node_name);
            if (node != null)
                instances.Add(node);
            if (node_name != null && mirrored_copies.TryGetValue(node_name, out List<Transform> copies))
                instances.AddRange(copies);
            return instances;
        }

        /// <summary>
        /// Registers a mirrored copy of a part of the scene (a mirrored animation channel, made with Object.Instantiate before any
        /// component was added): the copied glTF nodes become further instances of their originals.
        /// </summary>
        internal void Add_Mirrored_Copy(Transform original, Transform copy)
        {
            // Instantiate keeps the hierarchy, so both lists are in the same order
            Transform[] originals = original.GetComponentsInChildren<Transform>(true);
            Transform[] copies = copy.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < originals.Length && i < copies.Length; i++)
            {
                if (!nodes.TryGetValue(originals[i].name, out Transform node) || node != originals[i])
                    continue;
                if (!mirrored_copies.TryGetValue(node.name, out List<Transform> list))
                    mirrored_copies[node.name] = list = new List<Transform>();
                list.Add(copies[i]);
            }
        }

        /// <summary>
        /// Legacy animation clip of the GLB by its name (the Blender action), null if there is none. glTFast puts all clips on the Animation
        /// of the model; their curve paths start at the top glTF nodes.
        /// </summary>
        public AnimationClip Animation_Clip(string clip_name)
        {
            Animation animation = Model != null ? Model.GetComponent<Animation>() : null;
            return animation != null && clip_name != null ? animation.GetClip(clip_name) : null;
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
            {
                channel.roots.ForEach(Check);
                channel.parts.ForEach(p => Check(p.node));
            }
            foreach (PackAnchor anchor in Manifest.anchors)
                Check(anchor.node);
            foreach (PackLight light in Manifest.lights)
                Check(light.node);
            return missing;
        }

        /// <summary>
        /// Shows the objects of one setup: the roots of all other setups and the channels that are not part of this setup are hidden
        /// (a node shared by several setups, e.g. the canopy of setups 000-002, stays visible); channel parts are shown only in their
        /// setups, also in the mirrored copies.
        /// </summary>
        public void Show_Setup(string setup_id)
        {
            PackSetup active = Manifest.setups.Find(s => s.id == setup_id);
            var visible = new HashSet<string>();
            if (active != null)
                visible.UnionWith(active.roots);
            foreach (PackChannel channel in Manifest.Active_Channels(active))
                visible.UnionWith(channel.roots);

            foreach (PackSetup setup in Manifest.setups)
            {
                foreach (string root_name in setup.roots)
                    Set_Active(root_name, visible.Contains(root_name));
            }
            foreach (PackChannel channel in Manifest.channels)
            {
                foreach (string root_name in channel.roots)
                    Set_Active(root_name, visible.Contains(root_name));
                foreach (PackPart part in channel.parts)
                {
                    foreach (Transform node in Instances(part.node))
                        node.gameObject.SetActive(part.In_Setup(setup_id));
                }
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
            foreach (AudioClip clip in audio_clips.Values)
            {
                if (clip == null)
                    continue;
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(clip);
                else
                    UnityEngine.Object.DestroyImmediate(clip);
            }
            audio_clips.Clear();
            mirrored_copies.Clear();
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

        public const string audio_folder_name = "audio";

        public static async Task<LoadedHelicopterPack> Load_Async(string pack_folder, Transform parent, CancellationToken cancellation_token = default)
        {
            HelicopterPackManifest manifest = HelicopterPackManifest.Load(HelicopterPackLocator.Manifest_Path(pack_folder));
            string model_path = Path.GetFullPath(Path.Combine(pack_folder, manifest.model));
            if (!File.Exists(model_path))
                throw new FileNotFoundException("The model of the helicopter pack is missing", model_path);

            // glTFast reports its problems (e.g. a shader missing in a player build, an image it cannot decode) only through a logger
            var gltf = new GltfImport(materialGenerator: HelicopterPackMaterialGenerator.Instance(), logger: new ConsoleLogger());
            GameObject root = null;
            var times = new PackLoadTimes();
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                // mipmaps: the samplers of the exporter ask for trilinear filtering; without them the large textures shimmer at distance (V8)
                var import_settings = new ImportSettings
                {
                    AnimationMethod = AnimationMethod.Legacy,
                    GenerateMipMaps = true,
                    AnisotropicFilterLevel = HelicopterPackTextures.anisotropic_level,
                };
                gltf.AddImportAddonInstance(new HelicopterPackKtxLoader()); // KTX2 images as BC7 instead of DXT1
                if (!await gltf.LoadFile(model_path, new Uri(model_path), import_settings, cancellation_token))
                    throw new InvalidDataException(model_path + ": glTFast could not load the file (details in the Console)");
                times.gltf_seconds = stopwatch.Elapsed.TotalSeconds;
                // a negative mip bias: with mipmaps the pack textures are softer at distance than the scene model's (without mipmaps)
                for (int i = 0; i < gltf.TextureCount; i++)
                {
                    Texture2D texture = gltf.GetTexture(i);
                    if (texture != null)
                        HelicopterPackTextures.Apply_Sampling(texture);
                }

                root = new GameObject(manifest.id);
                root.SetActive(false); // all setups at once at the origin: not to be seen while the scene and the sounds load
                root.transform.SetParent(parent, false);
                Transform model = new GameObject("Pack_Model").transform;
                model.SetParent(root.transform, false);
                model.localRotation = axis_compensation;
                model.localScale = Vector3.one * manifest.scale;

                var instantiation_settings = new InstantiationSettings { SceneObjectCreation = SceneObjectCreation.Never };
                var instantiator = new GameObjectInstantiator(gltf, model, null, instantiation_settings);
                if (!await gltf.InstantiateMainSceneAsync(instantiator, cancellation_token))
                    throw new InvalidDataException(model_path + ": glTFast could not instantiate the scene (details in the Console)");
                times.scene_seconds = stopwatch.Elapsed.TotalSeconds - times.gltf_seconds;

                Dictionary<string, AudioClip> audio_clips = await Load_Audio_Async(pack_folder, cancellation_token);
                times.audio_seconds = stopwatch.Elapsed.TotalSeconds - times.gltf_seconds - times.scene_seconds;
                root.SetActive(true);
                return new LoadedHelicopterPack(manifest, pack_folder, root, model, gltf, audio_clips) { Load_Times = times };
            }
            catch
            {
                if (root != null)
                    UnityEngine.Object.Destroy(root);
                gltf.Dispose();
                throw;
            }
        }

        /// <summary>Sounds of the pack folder audio/ (wav, ogg), by file name without extension. A file that cannot be read is skipped.</summary>
        private static async Task<Dictionary<string, AudioClip>> Load_Audio_Async(string pack_folder, CancellationToken cancellation_token)
        {
            var clips = new Dictionary<string, AudioClip>();
            string audio_folder = Path.Combine(pack_folder, audio_folder_name);
            if (!Directory.Exists(audio_folder))
                return clips;

            foreach (string file in Directory.GetFiles(audio_folder))
            {
                string extension = Path.GetExtension(file).ToLowerInvariant();
                AudioType type = extension == ".wav" ? AudioType.WAV : extension == ".ogg" ? AudioType.OGGVORBIS : AudioType.UNKNOWN;
                if (type == AudioType.UNKNOWN)
                    continue;
                using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.GetFullPath(file)).AbsoluteUri, type))
                {
                    UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                    while (!operation.isDone)
                    {
                        cancellation_token.ThrowIfCancellationRequested();
                        await Task.Yield();
                    }
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogWarning("[HelicopterPack] " + file + " could not be loaded: " + request.error);
                        continue;
                    }
                    AudioClip clip = DownloadHandlerAudioClip.GetContent(request);
                    clip.name = Path.GetFileNameWithoutExtension(file);
                    clips[clip.name] = clip;
                }
            }
            return clips;
        }
    }
    // ##################################################################################
}
