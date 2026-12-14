using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace Trp.PostFx
{
	// カメラごとに一度だけ係数を求め、画像の逆投影と光源の順投影で共有する。
	internal readonly struct PaniniParameters
	{
		private readonly float _extentX;
		private readonly float _distance;
		private readonly float _scale;

		internal Vector4 ShaderParams => new(_extentX, _distance, _scale / (1f + _distance), 0f);

		internal PaniniParameters(Camera camera, PaniniProjection settings)
		{
			_extentX = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * camera.aspect;
			_distance = settings.distance.value;
			// Crop To Fit が1のとき、投影前後で画面の左右端が一致する。
			float edgeScale = (1f + _distance) / (1f + _distance * Mathf.Sqrt(1f + _extentX * _extentX));
			_scale = Mathf.Lerp(1f, edgeScale, settings.cropToFit.value);
		}

		internal Vector3 Project(Vector3 viewport)
		{
			if (_distance <= 0f) return viewport;
			float x = (2f * viewport.x - 1f) * _extentX;
			float factor = (1f + _distance) / (_scale * (1f + _distance * Mathf.Sqrt(1f + x * x)));
			return new Vector3((viewport.x - 0.5f) * factor + 0.5f, (viewport.y - 0.5f) * factor + 0.5f, viewport.z);
		}
	}

	[CreateAssetMenu(menuName = TrpConstants.PATH_CREATE_MENU_POST_FX + "PaniniProjection", fileName = nameof(PaniniProjectionPass))]
	public sealed class PaniniProjectionPass : PostFxSinglePassBase
	{
		private static readonly int IdPaniniParams = Shader.PropertyToID("_PaniniParams");

		private sealed class PassData
		{
			internal TextureHandle Src;
			internal Material Material;
			internal Vector4 Parameters;
		}

		public override LastTarget RecordRenderGraph(ref PassParams passParams, TextureHandle src, TextureHandle dst, VolumeStack volumeStack)
		{
			var settings = volumeStack.GetComponent<PaniniProjection>();
			if (!settings || !settings.active || !settings.IsActive() || passParams.Camera.orthographic)
				return LastTarget.None;

			// 実際に投影パスを通った場合のみ、後続のフレア描画で座標を補正する。
			passParams.Panini = new PaniniParameters(passParams.Camera, settings);
			using var builder = passParams.RenderGraph.AddRasterRenderPass(Sampler.name, out PassData data, Sampler);
			data.Src = src;
			data.Material = PassMaterial;
			data.Parameters = passParams.Panini.ShaderParams;
			builder.UseTexture(src, AccessFlags.Read);
			builder.SetRenderAttachment(dst, 0, AccessFlags.WriteAll);
			builder.SetRenderFunc<PassData>(static (data, context) =>
			{
				data.Material.SetVector(IdPaniniParams, data.Parameters);
				Blit(context.cmd, data.Src, data.Material, 0);
			});
			return LastTarget.Dst;
		}
	}
}
