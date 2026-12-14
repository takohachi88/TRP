using Trp;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TrpEditor.PostFx
{
	internal abstract class LensFlareSrpInspector : Editor
	{
		protected abstract string Message { get; }

		protected void OnEnable()
		{
			// Inspectorの再描画で同じ警告を繰り返さないよう、生成時に一度だけ出力する。
			Debug.LogWarning(Message, target);
		}

		public override void OnInspectorGUI()
		{
			EditorGUILayout.HelpBox(Message, MessageType.Warning);
		}
	}

	[CanEditMultipleObjects, CustomEditor(typeof(LensFlareComponentSRP)), SupportedOnRenderPipeline(typeof(TrpAsset))]
	internal sealed class LensFlareSrpComponentInspector : LensFlareSrpInspector
	{
		protected override string Message => "TRP では Lens Flare (SRP) は描画されません。Add Component > Rendering > TRP > LensFlare を使用してください。";
	}

	[CanEditMultipleObjects, CustomEditor(typeof(LensFlareDataSRP)), SupportedOnRenderPipeline(typeof(TrpAsset))]
	internal sealed class LensFlareSrpDataInspector : LensFlareSrpInspector
	{
		protected override string Message => "TRP ではこのSRP組み込み版データは使用されません。Create > Rendering > TRP > LensFlare で TRP 版を作成してください。";
	}
}
