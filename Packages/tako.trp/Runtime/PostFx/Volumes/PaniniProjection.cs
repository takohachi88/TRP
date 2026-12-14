using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trp.PostFx
{
	[Serializable, VolumeComponentMenu("TRP/Panini Projection"), SupportedOnRenderPipeline(typeof(TrpAsset))]
	public sealed class PaniniProjection : VolumeComponent, IPostProcessComponent
	{
		[Tooltip("広角カメラで画面の左右に生じる引き伸ばしを軽減します。0で無効です。")]
		public ClampedFloatParameter distance = new(0f, 0f, 1f);

		[Tooltip("投影後の黒い余白が消えるまで画面を拡大します。")]
		public ClampedFloatParameter cropToFit = new(1f, 0f, 1f);

		public bool IsActive() => distance.value > 0f;
	}
}
