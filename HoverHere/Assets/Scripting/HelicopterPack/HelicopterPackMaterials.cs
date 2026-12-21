using GLTFast;
using GLTFast.Materials;
using GLTFast.Schema;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Material = UnityEngine.Material;

namespace HoverHere.HelicopterPack
{
    // ##################################################################################
    // glTFast's URP generator without the camera opaque texture approximates KHR_materials_transmission (canopy glass) by lowering the
    // base colour alpha and choosing the shader mode Premultiply, which it does not implement: the material stays opaque (_Surface 0,
    // ZWrite on) with an almost invisible alpha. Transmission glass is therefore built as plain alpha blending with the alpha of the
    // glTF material, as in the Blender file.
    // ##################################################################################
    public sealed class HelicopterPackMaterialGenerator : UniversalRPMaterialGenerator
    {        private static HelicopterPackMaterialGenerator instance;

        private HelicopterPackMaterialGenerator(UniversalRenderPipelineAsset render_pipeline_asset) : base(render_pipeline_asset)
        {
        }

        /// <summary>The generator for the packs, null (glTFast's default) when the active render pipeline is not URP.</summary>
        public static IMaterialGenerator Instance()
        {
            if (instance == null)
            {
                var asset = (QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
                if (asset == null)
                    return null;
                instance = new HelicopterPackMaterialGenerator(asset);
            }
            return instance;
        }

        protected override ShaderMode? ApplyTransmissionShaderFeatures(MaterialBase gltfMaterial)
        {
            return ShaderMode.Blend;
        }

        protected override RenderQueue? ApplyTransmission(ref Color baseColorLinear, IGltfReadable gltf, Transmission transmission, Material material, RenderQueue? renderQueue)
        {
            return renderQueue;
        }
    }
    // ##################################################################################
}