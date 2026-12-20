using System;
using System.Collections.Generic;
using System.Globalization;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Profiling;

namespace HoverHere.HelicopterPack
{
    /// <summary>Durations of the steps of HelicopterPackLoader.Load_Async [s].</summary>
    public struct PackLoadTimes
    {
        public double gltf_seconds;  // GLB read; meshes, materials and textures created (textures decoded and uploaded)
        public double scene_seconds; // GameObjects of the glTF scene instantiated
        public double audio_seconds; // sounds of audio/ loaded
    }



    // ##################################################################################
    // Checks of a loaded pack for the log (HELICOPTER_PACK_SPEC.md chapter 9, V8, V10, V11): one report line per load, and an error for objects
    // whose material has no usable shader - e.g. the glTFast shader graphs missing in a player build, which renders them magenta.
    // ##################################################################################
    public static class HelicopterPackDiagnostics
    {
        public static string Load_Report(LoadedHelicopterPack pack, double apply_seconds, double total_seconds, long allocated_before)
        {
            var meshes = new HashSet<Mesh>();
            foreach (Transform node in pack.All_Nodes)
            {
                MeshFilter filter = node.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null)
                    meshes.Add(filter.sharedMesh);
                SkinnedMeshRenderer skinned = node.GetComponent<SkinnedMeshRenderer>();
                if (skinned != null && skinned.sharedMesh != null)
                    meshes.Add(skinned.sharedMesh);
            }
            long vertices = 0, triangles = 0;
            foreach (Mesh mesh in meshes)
            {
                vertices += mesh.vertexCount;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    if (mesh.GetTopology(s) == MeshTopology.Triangles)
                        triangles += mesh.GetIndexCount(s) / 3;
                }
            }

            int textures = 0;
            long texture_bytes = 0;
            var formats = new SortedDictionary<string, int>();
            var wide = new List<string>();
            foreach (Texture2D texture in pack.Textures)
            {
                textures++;
                texture_bytes += Gpu_Bytes(texture);
                string format = texture.format.ToString();
                formats[format] = formats.TryGetValue(format, out int count) ? count + 1 : 1;
                if (Is_16_Bit_Per_Channel(texture.format))
                    wide.Add(texture.name + " " + texture.width + "x" + texture.height + " " + format);
            }
            var format_list = new List<string>();
            foreach (KeyValuePair<string, int> entry in formats)
                format_list.Add(entry.Key + " x" + entry.Value);

            PackLoadTimes times = pack.Load_Times;
            return string.Format(CultureInfo.InvariantCulture,
                "[HelicopterPack] {0}: loaded in {1:F2} s (glTF {2:F2} s, scene {3:F2} s, sounds {4:F2} s, compatibility hierarchy {5:F2} s); " +
                "{6} nodes, {7} meshes ({8:F0}k vertices, {9:F0}k triangles), {10} materials, {11} textures ({12:F0} MB on the GPU; {13}{14}); " +
                "memory allocated by Unity {15:+0;-0} MB",
                pack.Manifest.id, total_seconds, times.gltf_seconds, times.scene_seconds, times.audio_seconds, apply_seconds,
                pack.Node_Count, meshes.Count, vertices / 1000.0, triangles / 1000.0, pack.Material_Count, textures, texture_bytes / 1048576.0,
                string.Join(", ", format_list), wide.Count > 0 ? "; 16 bit per channel: " + string.Join(", ", wide) : "",
                (Profiler.GetTotalAllocatedMemoryLong() - allocated_before) / 1048576);
        }

        /// <summary>Number of objects of the pack whose material is missing or has no usable shader; logs an error naming the first ones.</summary>
        public static int Check_Materials(LoadedHelicopterPack pack)
        {
            var broken = new List<string>();
            foreach (Transform node in pack.All_Nodes)
            {
                Renderer renderer = node.GetComponent<Renderer>();
                if (renderer == null)
                    continue;
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null)
                    {
                        broken.Add(node.name + " (no material)");
                        break;
                    }
                    Shader shader = material.shader;
                    if (shader == null || !shader.isSupported || shader.name == "Hidden/InternalErrorShader")
                    {
                        broken.Add(node.name + " (" + material.name + ", shader " + (shader != null ? shader.name : "none") + ")");
                        break;
                    }
                }
            }
            if (broken.Count > 0)
                Debug.LogError("[HelicopterPack] " + pack.Manifest.id + ": " + broken.Count + " objects have no usable shader and render magenta (glTFast shaders not in the build?): " +
                               string.Join(", ", broken.GetRange(0, Mathf.Min(5, broken.Count))) + (broken.Count > 5 ? ", ..." : ""));
            return broken.Count;
        }

        private static long Gpu_Bytes(Texture2D texture)
        {
            long bytes = 0;
            for (int mip = 0; mip < texture.mipmapCount; mip++)
                bytes += GraphicsFormatUtility.ComputeMipmapSize(Mathf.Max(1, texture.width >> mip), Mathf.Max(1, texture.height >> mip), texture.graphicsFormat);
            return bytes;
        }

        private static bool Is_16_Bit_Per_Channel(TextureFormat format)
        {
            return format == TextureFormat.RGBA64 || format == TextureFormat.RGB48 || format == TextureFormat.RG32 || format == TextureFormat.R16 ||
                   format == TextureFormat.RGBAHalf || format == TextureFormat.RGHalf || format == TextureFormat.RHalf;
        }
    }



    // ##################################################################################
    // Command line flag -helicopter-pack-stats: every 20 s the averages of the render counters, the frame time and the memory are logged with the
    // shown helicopter (scene model or pack, VR or not), to compare the scene models and the packs in a player (V8).
    // ##################################################################################
    public sealed class HelicopterPackRenderStats : MonoBehaviour
    {
        public const string command_line_flag = "-helicopter-pack-stats";
        public const float interval_seconds = 20f;

        /// <summary>Describes what is shown, e.g. "Logo600SE_V3 pack".</summary>
        public Func<string> Describe;

        private ProfilerRecorder batches, draw_calls, set_pass_calls, triangles, vertices;
        private double sum_batches, sum_draw_calls, sum_set_pass_calls, sum_triangles, sum_vertices, sum_frame_seconds;
        private float max_frame_seconds;
        private int frames;
        private float next_report;

        public static bool Requested()
        {
            foreach (string argument in Environment.GetCommandLineArgs())
            {
                if (argument == command_line_flag)
                    return true;
            }
            return false;
        }

        private void OnEnable()
        {
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            draw_calls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            set_pass_calls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            vertices = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
            Reset_Sums();
        }

        private void OnDisable()
        {
            batches.Dispose();
            draw_calls.Dispose();
            set_pass_calls.Dispose();
            triangles.Dispose();
            vertices.Dispose();
        }

        private void Update()
        {
            frames++;
            sum_batches += batches.LastValue;
            sum_draw_calls += draw_calls.LastValue;
            sum_set_pass_calls += set_pass_calls.LastValue;
            sum_triangles += triangles.LastValue;
            sum_vertices += vertices.LastValue;
            float frame_seconds = Time.unscaledDeltaTime;
            sum_frame_seconds += frame_seconds;
            max_frame_seconds = Mathf.Max(max_frame_seconds, frame_seconds);
            if (Time.unscaledTime < next_report)
                return;

            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[HelicopterPack] render stats, {0}: {1} frames, {2:F1} ms average ({3:F1} ms max), batches {4:F0}, draw calls {5:F0}, set pass calls {6:F0}, " +
                "triangles {7:F0}k, vertices {8:F0}k; memory allocated {9} MB, reserved {10} MB, textures {11} MB",
                Describe != null ? Describe() : "", frames, 1000.0 * sum_frame_seconds / frames, 1000.0 * max_frame_seconds, sum_batches / frames,
                sum_draw_calls / frames, sum_set_pass_calls / frames, sum_triangles / frames / 1000.0, sum_vertices / frames / 1000.0,
                Profiler.GetTotalAllocatedMemoryLong() / 1048576, Profiler.GetTotalReservedMemoryLong() / 1048576, Texture.currentTextureMemory / 1048576));
            Reset_Sums();
        }

        private void Reset_Sums()
        {
            sum_batches = sum_draw_calls = sum_set_pass_calls = sum_triangles = sum_vertices = sum_frame_seconds = 0;
            max_frame_seconds = 0;
            frames = 0;
            next_report = Time.unscaledTime + interval_seconds;
        }
    }
}
