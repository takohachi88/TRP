#if UNITY_EDITOR
using UnityEngine.Rendering;

namespace Trp.PostFx
{
	// パイプラインの生存期間に合わせて一度だけ登録し、すべてのカメラで共有する。
	internal static class LensFlareDebug
	{
		private const string PanelName = "Lens Flare";
		internal static bool ShowOverdraw { get; private set; }
		internal static float RedIntensity { get; private set; } = 0.05f;

		internal static void Register()
		{
			var panel = DebugManager.instance.GetPanel(PanelName, true);
			panel.children.Add(new DebugUI.BoolField
			{
				displayName = "Show Overdraw",
				getter = static () => ShowOverdraw,
				setter = static value =>
				{
					ShowOverdraw = value;
					UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
				}
			});
			panel.children.Add(new DebugUI.FloatField
			{
				displayName = "Red Intensity",
				min = static () => 0.001f,
				max = static () => 1f,
				getter = static () => RedIntensity,
				setter = static value =>
				{
					RedIntensity = value;
					UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
				}
			});
		}

		internal static void Dispose()
		{
			DebugManager.instance.RemovePanel(PanelName);
			ShowOverdraw = false;
		}
	}
}
#endif
