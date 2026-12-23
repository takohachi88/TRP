using Trp;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using static UnityEditor.Rendering.ShadowCascadeGUI;

namespace TrpEditor
{
	[CustomEditor(typeof(Shadows))]
	internal sealed class ShadowsEditor : VolumeComponentEditor
	{
		private SerializedDataParameter _distance, _count, _last;
		private SerializedDataParameter[] _splits, _borders;
		private Cascade[] _cascades;
		private bool _metric = true;

		public override void OnEnable()
		{
			PropertyFetcher<Shadows> f = new(serializedObject);
			_distance = Unpack(f.Find(x => x.maxShadowDistance));
			_count = Unpack(f.Find(x => x.cascadeCount));
			_last = Unpack(f.Find(x => x.lastBorder));
			_splits = new[] { Unpack(f.Find(x => x.split1)), Unpack(f.Find(x => x.split2)), Unpack(f.Find(x => x.split3)) };
			_borders = new[] { Unpack(f.Find(x => x.border1)), Unpack(f.Find(x => x.border2)), Unpack(f.Find(x => x.border3)) };
		}

		public override void OnInspectorGUI()
		{
			PropertyField(_distance);
			PropertyField(_count);
			_metric = EditorGUILayout.Popup("Working Unit", _metric ? 0 : 1, new[] { "Meters", "Percent" }) == 0;
			int count = Mathf.Clamp(_count.value.intValue, 1, 4);
			float distance = _distance.value.floatValue;
			bool metric = _metric && distance > 0;
			if (_cascades?.Length != count) _cascades = new Cascade[count];

			// 分割は累積距離、フェードはその区間の幅を基準に表示する。
			float start = 0;
			for (int i = 0; i < count; i++)
			{
				bool last = i == count - 1;
				float end = last ? 1f : Slider(_splits[i], $"Split {i + 1}", metric ? distance : 100f,
					start + 0.001f, 1f - (count - i - 1) * 0.001f);
				var border = last ? _last : _borders[i];
				float size = end - start;
				_cascades[i] = new Cascade
				{
					size = size,
					borderSize = Slider(border, last ? "Last Border" : $"Border {i + 1}", metric ? size * distance : 100f, 0, 1),
					cascadeHandleState = last ? HandleState.Hidden : State(_splits[i]),
					borderHandleState = State(border)
				};
				start = end;
			}

			// ドラッグ時だけ書き戻し、無効なOverrideの保存値は変更しない。
			EditorGUI.BeginChangeCheck();
			DrawCascades(ref _cascades, metric, distance);
			if (!EditorGUI.EndChangeCheck()) return;
			float sum = 0;
			for (int i = 0; i < count; i++)
			{
				sum += _cascades[i].size;
				if (i < count - 1 && State(_splits[i]) == HandleState.Enabled)
					_splits[i].value.floatValue = sum;
				var border = i == count - 1 ? _last : _borders[i];
				if (State(border) == HandleState.Enabled) border.value.floatValue = _cascades[i].borderSize;
			}
		}

		private static HandleState State(SerializedDataParameter p) =>
			p.overrideState.boolValue ? HandleState.Enabled : HandleState.Disabled;

		private static float Slider(SerializedDataParameter p, string label, float scale, float min, float max)
		{
			using var row = new EditorGUILayout.HorizontalScope();
			p.overrideState.boolValue = EditorGUILayout.Toggle(p.overrideState.boolValue, GUILayout.Width(16));
			using var disabled = new EditorGUI.DisabledScope(!p.overrideState.boolValue);
			float value = Mathf.Clamp(p.value.floatValue, min, max);
			EditorGUI.BeginChangeCheck();
			float result = EditorGUILayout.Slider(label, value * scale, min * scale, max * scale);
			if (EditorGUI.EndChangeCheck()) p.value.floatValue = value = Mathf.Clamp(result / scale, min, max);
			return value;
		}
	}
}
