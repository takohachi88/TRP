using Unity.Profiling.LowLevel;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace Trp.PostFx
{
	/// <summary>
	/// LensFlare(data driven)のポストエフェクト。
	/// URPから移植。
	/// </summary>
	[CreateAssetMenu(menuName = TrpConstants.PATH_CREATE_MENU_POST_FX + "LensFlareDataDriven", fileName = nameof(LfddPass))]
	public class LfddPass : PostFxPassBase
	{
		[SerializeField] private Shader _shader;
		private Material _material;
#if UNITY_EDITOR
		private static readonly int OverdrawIntensity = Shader.PropertyToID("_TrpFlareOverdrawIntensity");
		private int _overdrawPass;
#endif

		private static readonly ProfilingSampler SamplerDataDrivenOcclusion = ProfilingSampler.Create(nameof(LfddPass) + ".DataDrivenOcclusion", MarkerFlags.Default);
		private static readonly ProfilingSampler SamplerDataDriven = ProfilingSampler.Create(nameof(LfddPass) + ".DataDriven", MarkerFlags.Default);

		protected override void OnInitialize()
		{
			_material = CoreUtils.CreateEngineMaterial(_shader);
#if UNITY_EDITOR
			_overdrawPass = _material.FindPass("LensFlareOverdraw");
#endif
		}

		protected override void OnDispose()
		{
			CoreUtils.Destroy(_material);
		}

		private class PassData
		{
			internal TextureHandle Dst;
			internal bool OcclusionAvailable;
			internal int OverdrawPass;
#if UNITY_EDITOR
			internal float RedIntensity;
#endif
			internal Material Material;
			internal Rect Viewport;
			internal float Width;
			internal float Height;
			internal Camera Camera;
			internal PaniniParameters Panini;
		}

		public override LastTarget RecordRenderGraph(ref PassParams passParams, TextureHandle src, TextureHandle dst, VolumeStack volumeStack)
		{
			RenderGraph renderGraph = passParams.RenderGraph;
			var flares = LensFlareCommonTrp.Instance;
			if (flares.IsEmpty()) return LastTarget.None;

			TextureHandle occlusionHandle = default;
			if (passParams.CameraTextures.TextureDepth.IsValid() && LensFlareCommonTrp.IsOcclusionRTCompatible()
				&& flares.NeedsOcclusion(passParams.Camera))
			{
				occlusionHandle = renderGraph.ImportTexture(LensFlareCommonTrp.occlusionRT);
				using IUnsafeRenderGraphBuilder builder = renderGraph.AddUnsafePass(SamplerDataDrivenOcclusion.name, out PassData passData, SamplerDataDrivenOcclusion);
				builder.UseTexture(occlusionHandle, AccessFlags.Write);
				passData.Material = _material;
				passData.Width = passParams.AttachmentSize.x;
				passData.Height = passParams.AttachmentSize.y;
				passData.Camera = passParams.Camera;
				passData.Panini = passParams.Panini;

				builder.UseTexture(passParams.CameraTextures.TextureDepth, AccessFlags.Read);
				builder.AllowPassCulling(false);
				builder.SetRenderFunc<PassData>(static (passData, context) =>
				{
					Camera camera = passData.Camera;
					Matrix4x4 nonJitteredViewProjMatrix0 = GL.GetGPUProjectionMatrix(camera.projectionMatrix, true) * camera.worldToCameraMatrix;

					LensFlareCommonTrp.ComputeOcclusion(
						passData.Material, camera,
						passData.Width, passData.Height, passData.Panini,
						true,
						camera.transform.position,
						nonJitteredViewProjMatrix0,
						CommandBufferHelpers.GetNativeCommandBuffer(context.cmd),
						false, false, null, null);
				});
			}

			using (IUnsafeRenderGraphBuilder builder = renderGraph.AddUnsafePass(SamplerDataDriven.name, out PassData passData, SamplerDataDriven))
			{
				passData.Dst = src;
				passData.OverdrawPass = -1;
#if UNITY_EDITOR
				if (LensFlareDebug.ShowOverdraw)
				{
					passData.OverdrawPass = _overdrawPass;
					passData.RedIntensity = LensFlareDebug.RedIntensity;
				}
#endif
				builder.UseTexture(src, AccessFlags.ReadWrite);
				passData.Material = _material;
				passData.Width = passParams.AttachmentSize.x;
				passData.Height = passParams.AttachmentSize.y;
				passData.Viewport.x = 0.0f;
				passData.Viewport.y = 0.0f;
				TextureDesc desc = renderGraph.GetTextureDesc(src);
				passData.Viewport.width = desc.width;
				passData.Viewport.height = desc.height;
				passData.Camera = passParams.Camera;
				passData.Panini = passParams.Panini;

				passData.OcclusionAvailable = occlusionHandle.IsValid();
				if (passData.OcclusionAvailable)
					builder.UseTexture(occlusionHandle, AccessFlags.Read);
				builder.AllowPassCulling(false);
				builder.SetRenderFunc<PassData>(static (passData, context) =>
				{
					Camera camera = passData.Camera;
					Matrix4x4 nonJitteredViewProjMatrix0 = GL.GetGPUProjectionMatrix(camera.projectionMatrix, true) * camera.worldToCameraMatrix;

#if UNITY_EDITOR
					if (passData.OverdrawPass >= 0)
						context.cmd.SetGlobalFloat(OverdrawIntensity, passData.RedIntensity);
#endif
					LensFlareCommonTrp.DoLensFlareDataDrivenCommon(
						passData.Material, camera, passData.Viewport,
						passData.Width, passData.Height, passData.Panini,
						true,
						camera.transform.position,
						nonJitteredViewProjMatrix0,
						CommandBufferHelpers.GetNativeCommandBuffer(context.cmd),
						false, false, null, null,
						passData.Dst,
						(Light light, Camera cam, Vector3 wo) => { return GetLensFlareLightAttenuation(light, cam, wo); },
						false, passData.OcclusionAvailable, passData.OverdrawPass);
				});
			}

			return LastTarget.Src;
		}

		private static float GetLensFlareLightAttenuation(Light light, Camera cam, Vector3 wo)
		{
			if (light != null)
			{
				switch (light.type)
				{
					case LightType.Directional:
						return LensFlareCommonSRP.ShapeAttenuationDirLight(light.transform.forward, cam.transform.forward);
					case LightType.Point:
						return LensFlareCommonSRP.ShapeAttenuationPointLight();
					case LightType.Spot:
						return LensFlareCommonSRP.ShapeAttenuationSpotConeLight(light.transform.forward, wo, light.spotAngle, light.innerSpotAngle / 180.0f);
					default:
						return 1.0f;
				}
			}
			return 1.0f;
		}
	}
}