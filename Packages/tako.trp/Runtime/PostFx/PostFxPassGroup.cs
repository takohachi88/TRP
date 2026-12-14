using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;

namespace Trp.PostFx
{
	/// <summary>
	/// ポストエフェクトの処理。
	/// </summary>
	[CreateAssetMenu(menuName = TrpConstants.PATH_CREATE_MENU_POST_FX + "PostFxPassGroup", fileName = nameof(PostFxPassGroup))]
	public class PostFxPassGroup : ScriptableObject
	{
		[SerializeField] private PostFxPassBase[] _passes;
		private UberPass _uberPass;

		public void Initialize()
		{
			_uberPass = null;
			foreach (PostFxPassBase pass in _passes)
			{
				pass.Initialize();
				if (_uberPass == null && pass is UberPass uber) _uberPass = uber;
			}
		}

		internal TextureHandle RecordRenderGraph(ref PassParams passParams)
		{
			RenderGraph renderGraph = passParams.RenderGraph;
			TextureHandle src = passParams.CameraTextures.AttachmentColor;

			VolumeStack volumeStack = VolumeManager.instance.stack;

			// Bloomなどを合成する前のHDRカラーで測光し、露出のフィードバックを避ける。
			passParams.CameraTextures.AutoExposure = _uberPass != null
				? _uberPass.RecordAutoExposure(ref passParams, src, volumeStack)
				: default;

			TextureDesc desc = new(passParams.AttachmentSize.x, passParams.AttachmentSize.y)
			{
				format = RenderingUtils.ColorFormat(passParams.UseHdr, passParams.UseAlpha),
			};
			desc.name = "PostFxDst";
			desc.clearBuffer = true;
			TextureHandle dst = renderGraph.CreateTexture(desc);

#if UNITY_EDITOR
			// 赤い矩形をBloomや色補正に通さず、重なりの強度をそのまま表示する。
			LfddPass overdrawPass = null;
#endif
			foreach (PostFxPassBase pass in _passes)
			{
#if UNITY_EDITOR
				if (LensFlareDebug.ShowOverdraw && pass is LfddPass flarePass)
				{
					overdrawPass = flarePass;
					continue;
				}
#endif
				LastTarget target = pass.RecordRenderGraph(ref passParams, src, dst, volumeStack);
				if (target == LastTarget.Dst) (src, dst) = (dst, src);
			}

#if UNITY_EDITOR
			if (overdrawPass) overdrawPass.RecordRenderGraph(ref passParams, src, dst, volumeStack);
#endif
			if (!src.Equals(passParams.CameraTextures.AttachmentColor)) RenderingUtils.AddBlitPass(renderGraph, src, passParams.CameraTextures.AttachmentColor, false, "Copy");

			return src;
		}

		public void Dispose()
		{
			foreach (var pass in _passes) pass.Dispose();
		}
	}
}
