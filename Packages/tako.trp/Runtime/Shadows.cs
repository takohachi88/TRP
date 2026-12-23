using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trp
{
	/// <summary>カメラごとの影の範囲。分割位置と段数を一緒に切り替えるため補間しない。</summary>
	[Serializable, VolumeComponentMenu("TRP/Shadows"), SupportedOnRenderPipeline(typeof(TrpAsset))]
	public sealed class Shadows : VolumeComponent
	{
		public NoInterpMinFloatParameter maxShadowDistance = new(50f, 0f);
		public NoInterpClampedIntParameter cascadeCount = new(4, 1, 4);
		// 分割位置は最大距離に対する累積比率。
		public NoInterpClampedFloatParameter split1 = new(0.052010056f, 0f, 1f);
		public NoInterpClampedFloatParameter split2 = new(0.18844216f, 0f, 1f);
		public NoInterpClampedFloatParameter split3 = new(0.460804f, 0f, 1f);
		// フェード幅は各区間の長さに対する比率。最終段は影そのものを消す。
		public NoInterpClampedFloatParameter border1 = new(0.1f, 0f, 1f);
		public NoInterpClampedFloatParameter border2 = new(0.1f, 0f, 1f);
		public NoInterpClampedFloatParameter border3 = new(0.1f, 0f, 1f);
		public NoInterpClampedFloatParameter lastBorder = new(0.1f, 0f, 1f);

		internal static Vector3 ValidateCascadeRatios(Vector3 ratios, int count)
		{
			// 隣り合う分割位置と最後の境界 (1) の間に最小幅を確保する。
			const float minSize = 0.001f;
			float previous = 0f;
			for (int i = 0; i < count - 1; i++)
			{
				float remaining = (count - 1 - i) * minSize;
				ratios[i] = Mathf.Clamp(ratios[i], previous + minSize, 1f - remaining);
				previous = ratios[i];
			}
			return ratios;
		}
	}
}
