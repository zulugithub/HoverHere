using System;
using System.Threading;
using System.Threading.Tasks;
using GLTFast;
using GLTFast.Addons;
using KtxUnity;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace HoverHere.HelicopterPack
{
    // ##################################################################################
    // Texture quality of helicopter packs (HELICOPTER_PACK_SPEC.md, chapter 9)
    //   - KTX2 textures are transcoded to BC7: KTX for Unity would pick DXT1 (BC1) for RGB, which is too coarse for the 4096 px colour
    //     and normal maps of a pack (blocky colours, normals off by 2 degrees on average; BC7 0.8). Red-only maps keep the package choice.
    //   - Sampling: the scene model's textures have no mipmaps and are always sampled at full resolution; the pack textures have a full
    //     mip chain, which blurs them at distance. A negative mip bias and anisotropic filtering bring the sharpness back.
    // ##################################################################################
    public static class HelicopterPackTextures
    {
        public const int anisotropic_level = 16;

        /// <summary>Texture.mipMapBias of all pack textures: -0.75 gives the sharpness of the scene model's textures without noticeable shimmering.</summary>
        public const float mip_map_bias = -0.75f;

        public static void Apply_Sampling(Texture2D texture)
        {
            texture.anisoLevel = anisotropic_level;
            texture.mipMapBias = mip_map_bias;
        }

        /// <summary>Loads a KTX2 file as BC7 where the platform supports it, else as the package chooses (always for red-only maps).</summary>
        public static async Task<TextureResult> Load_Ktx_Async(NativeArray<byte>.ReadOnly data, bool linear, bool readable, bool red_only)
        {
            var ktx = new KtxTexture();
            try
            {
                ErrorCode error = ktx.Open(data);
                if (error != ErrorCode.Success)
                    return new TextureResult(error);

                GraphicsFormat target = linear ? GraphicsFormat.RGBA_BC7_UNorm : GraphicsFormat.RGBA_BC7_SRGB;
                // KtxTexture.LoadTexture2D(GraphicsFormat) cannot keep a CPU copy of the texture
                if (red_only || readable || !SystemInfo.IsFormatSupported(target, GraphicsFormatUsage.Sample))
                    return await ktx.LoadTexture2D(linear, readable);
                return await ktx.LoadTexture2D(target);
            }
            finally
            {
                ktx.Dispose();
            }
        }
    }
    // ##################################################################################



    // ##################################################################################
    // glTFast add-on: the KTX2 images of a pack are loaded by HelicopterPackTextures.Load_Ktx_Async (glTFast itself gives no control over the
    // transcode target). Usage: gltf.AddImportAddonInstance(new HelicopterPackKtxLoader()) before loading.
    // ##################################################################################
    public sealed class HelicopterPackKtxLoader : ImportAddonInstance, ITextureImageLoader
    {
        private static readonly byte[] ktx2_identifier = { 0xAB, 0x4B, 0x54, 0x58, 0x20, 0x32, 0x30, 0xBB, 0x0D, 0x0A, 0x1A, 0x0A };

        public override bool SupportsGltfExtension(string extensionName)
        {
            return false;
        }

        public override void Inject(GltfImportBase gltfImport)
        {
            gltfImport.AddImportAddonInstance(this);
        }

        public override void Inject(IInstantiator instantiator)
        {
        }

        public override void Dispose()
        {
        }

        // images are chosen by their content, the textures keep the image glTFast derives from KHR_texture_basisu
        public bool IsAbleToLoad(GLTFast.Schema.TextureBase texture, out int imageIndex)
        {
            imageIndex = -1;
            return false;
        }

        public bool IsAbleToLoad(ReadOnlySpan<byte> data)
        {
            return data.StartsWith(ktx2_identifier);
        }

        public async Task<ImageResult> LoadImageAsync(NativeArray<byte>.ReadOnly data, ImageLoadSettings settings, CancellationToken cancellationToken)
        {
            TextureResult result = await HelicopterPackTextures.Load_Ktx_Async(data, settings.Linear, settings.Readable, settings.Channels == TextureChannels.Red);
            if (result.errorCode != ErrorCode.Success || result.texture == null)
            {
                Debug.LogWarning("[HelicopterPack] a KTX2 image could not be decoded: " + result.errorCode);
                return default;
            }
            return new ImageResult(result.texture, result.orientation.IsYFlipped());
        }

        public Task<ImageResult> LoadImage(NativeArray<byte>.ReadOnly data, bool linear, bool readable, bool generateMipMaps, CancellationToken cancellationToken)
        {
            return LoadImageAsync(data, new ImageLoadSettings(linear, readable, generateMipMaps, TextureChannels.Rgba), cancellationToken);
        }
    }
    // ##################################################################################
}
