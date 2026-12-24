using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace FactoryTycoon.UI
{
    public enum FactoryChartMode
    {
        DualLine = 0,
        GroupedBars = 1
    }

    /// <summary>
    /// Crisp, resolution-independent vector chart element powered by Unity 6 UI Toolkit Painter2D.
    /// Supports DualLine (area + two lines) and GroupedBars (paired bars + net line),
    /// with live pointer hover crosshair and data-index callback for rich floating tooltips.
    /// </summary>
    public sealed class FactoryChartElement : VisualElement
    {
        private const float PadLeft = 44f;
        private const float PadRight = 10f;
        private const float PadTop = 10f;
        private const float PadBottom = 18f;

        private readonly Label _yMaxLabel;
        private readonly Label _yMidLabel;
        private readonly Label _yMinLabel;
        private readonly Label _xStartLabel;
        private readonly Label _xEndLabel;
        private readonly Label _emptyLabel;

        private FactoryChartMode _mode = FactoryChartMode.DualLine;
        private readonly List<float> _seriesA = new List<float>();
        private readonly List<float> _seriesB = new List<float>();
        private readonly List<float> _seriesC = new List<float>(); // Optional 3rd line (e.g. Net Profit on bars)
        private readonly List<string> _xLabels = new List<string>();

        private Color _colorA = new Color(0.46f, 0.78f, 0.35f, 1f);
        private Color _colorB = new Color(0.95f, 0.76f, 0.18f, 1f);
        private Color _colorC = new Color(0.42f, 0.78f, 0.96f, 1f);
        private Func<float, string> _yFormatter;
        private bool _forceZeroBaseline;
        private float _cachedMin;
        private float _cachedMax = 100f;
        private int _hoveredIndex = -1;

        public event Action<int, Vector2> OnHoverPointChanged;

        public int DataCount => _seriesA.Count;
        public int HoveredIndex => _hoveredIndex;

        public FactoryChartElement()
        {
            style.position = Position.Relative;
            style.width = Length.Percent(100);
            style.height = 118f;
            style.backgroundColor = new Color(0.055f, 0.075f, 0.098f, 0.85f);
            style.borderTopWidth = 1f;
            style.borderBottomWidth = 1f;
            style.borderLeftWidth = 1f;
            style.borderRightWidth = 1f;
            var borderCol = new Color(1f, 1f, 1f, 0.10f);
            style.borderTopColor = borderCol;
            style.borderBottomColor = borderCol;
            style.borderLeftColor = borderCol;
            style.borderRightColor = borderCol;
            style.borderTopLeftRadius = 4f;
            style.borderTopRightRadius = 4f;
            style.borderBottomLeftRadius = 4f;
            style.borderBottomRightRadius = 4f;
            style.overflow = Overflow.Hidden;

            _yMaxLabel = CreateAxisLabel(TextAnchor.UpperRight, left: 2f, width: PadLeft - 6f);
            _yMaxLabel.style.top = 3f;

            _yMidLabel = CreateAxisLabel(TextAnchor.MiddleRight, left: 2f, width: PadLeft - 6f);
            _yMidLabel.style.top = Length.Percent(42);

            _yMinLabel = CreateAxisLabel(TextAnchor.LowerRight, left: 2f, width: PadLeft - 6f);
            _yMinLabel.style.bottom = PadBottom - 2f;

            _xStartLabel = CreateAxisLabel(TextAnchor.LowerLeft, left: PadLeft, width: 80f);
            _xStartLabel.style.bottom = 2f;

            _xEndLabel = CreateAxisLabel(TextAnchor.LowerRight, left: 0f, width: 80f);
            _xEndLabel.style.left = StyleKeyword.Auto;
            _xEndLabel.style.right = PadRight;
            _xEndLabel.style.bottom = 2f;

            _emptyLabel = new Label
            {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    position = Position.Absolute,
                    left = 0,
                    right = 0,
                    top = 0,
                    bottom = 0,
                    unityTextAlign = TextAnchor.MiddleCenter,
                    fontSize = 11f,
                    color = new Color(0.68f, 0.74f, 0.78f, 0.85f),
                    whiteSpace = WhiteSpace.Normal,
                    paddingLeft = 14f,
                    paddingRight = 14f
                }
            };

            Add(_yMaxLabel);
            Add(_yMidLabel);
            Add(_yMinLabel);
            Add(_xStartLabel);
            Add(_xEndLabel);
            Add(_emptyLabel);

            generateVisualContent += OnGenerateVisualContent;
            RegisterCallback<PointerMoveEvent>(HandlePointerMove);
            RegisterCallback<PointerLeaveEvent>(HandlePointerLeave);
        }

        private static Label CreateAxisLabel(TextAnchor align, float left, float width)
        {
            return new Label
            {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    position = Position.Absolute,
                    left = left,
                    width = width,
                    fontSize = 9f,
                    color = new Color(0.66f, 0.73f, 0.78f, 0.82f),
                    unityTextAlign = align,
                    marginTop = 0,
                    marginBottom = 0,
                    marginLeft = 0,
                    marginRight = 0,
                    paddingTop = 0,
                    paddingBottom = 0,
                    paddingLeft = 0,
                    paddingRight = 0
                }
            };
        }

        public void SetData(
            FactoryChartMode mode,
            IReadOnlyList<float> seriesA,
            IReadOnlyList<float> seriesB,
            IReadOnlyList<string> xLabels,
            Color colorA,
            Color colorB,
            Func<float, string> yFormatter,
            string emptyMessage,
            bool forceZeroBaseline = false,
            IReadOnlyList<float> seriesC = null,
            Color? colorC = null)
        {
            _mode = mode;
            _colorA = colorA;
            _colorB = colorB;
            if (colorC.HasValue) _colorC = colorC.Value;
            _yFormatter = yFormatter ?? (v => v.ToString("0"));
            _forceZeroBaseline = forceZeroBaseline;

            _seriesA.Clear();
            _seriesB.Clear();
            _seriesC.Clear();
            _xLabels.Clear();

            if (seriesA != null)
            {
                for (int i = 0; i < seriesA.Count; i++) _seriesA.Add(seriesA[i]);
            }
            if (seriesB != null)
            {
                for (int i = 0; i < seriesB.Count; i++) _seriesB.Add(seriesB[i]);
            }
            if (seriesC != null)
            {
                for (int i = 0; i < seriesC.Count; i++) _seriesC.Add(seriesC[i]);
            }
            if (xLabels != null)
            {
                for (int i = 0; i < xLabels.Count; i++) _xLabels.Add(xLabels[i]);
            }

            if (_hoveredIndex >= _seriesA.Count)
            {
                _hoveredIndex = -1;
            }

            bool isEmpty = _seriesA.Count == 0;
            _emptyLabel.text = isEmpty ? (emptyMessage ?? string.Empty) : string.Empty;
            _emptyLabel.style.display = isEmpty ? DisplayStyle.Flex : DisplayStyle.None;

            ComputeBounds();
            UpdateAxisLabels();
            MarkDirtyRepaint();
        }

        private void ComputeBounds()
        {
            if (_seriesA.Count == 0)
            {
                _cachedMin = 0f;
                _cachedMax = 100f;
                return;
            }

            float min = float.MaxValue;
            float max = float.MinValue;
            for (int i = 0; i < _seriesA.Count; i++)
            {
                if (_seriesA[i] < min) min = _seriesA[i];
                if (_seriesA[i] > max) max = _seriesA[i];
            }
            for (int i = 0; i < _seriesB.Count; i++)
            {
                if (_seriesB[i] < min) min = _seriesB[i];
                if (_seriesB[i] > max) max = _seriesB[i];
            }
            for (int i = 0; i < _seriesC.Count; i++)
            {
                if (_seriesC[i] < min) min = _seriesC[i];
                if (_seriesC[i] > max) max = _seriesC[i];
            }

            if (_forceZeroBaseline)
            {
                if (min > 0f) min = 0f;
                if (max < 0f) max = 0f;
            }

            if (Mathf.Approximately(min, max))
            {
                float pad = Mathf.Max(10f, Mathf.Abs(max) * 0.2f);
                min = _forceZeroBaseline && min >= 0f ? 0f : min - pad;
                max = max + pad;
            }
            else
            {
                float range = max - min;
                max += range * 0.12f;
                if (!_forceZeroBaseline || min < 0f) min -= range * 0.08f;
            }

            _cachedMin = min;
            _cachedMax = max;
        }

        private void UpdateAxisLabels()
        {
            if (_seriesA.Count == 0)
            {
                _yMaxLabel.text = string.Empty;
                _yMidLabel.text = string.Empty;
                _yMinLabel.text = string.Empty;
                _xStartLabel.text = string.Empty;
                _xEndLabel.text = string.Empty;
                return;
            }

            _yMaxLabel.text = _yFormatter(_cachedMax);
            _yMidLabel.text = _yFormatter((_cachedMax + _cachedMin) * 0.5f);
            _yMinLabel.text = _yFormatter(_cachedMin);
            _xStartLabel.text = _xLabels.Count > 0 ? _xLabels[0] : string.Empty;
            _xEndLabel.text = _xLabels.Count > 1 ? _xLabels[_xLabels.Count - 1] : string.Empty;
        }

        private void HandlePointerMove(PointerMoveEvent evt)
        {
            if (_seriesA.Count == 0) return;

            float w = contentRect.width;
            float plotW = Mathf.Max(1f, w - PadLeft - PadRight);
            float relX = Mathf.Clamp((evt.localPosition.x - PadLeft) / plotW, 0f, 1f);

            int idx;
            if (_mode == FactoryChartMode.GroupedBars || _seriesA.Count == 1)
            {
                idx = Mathf.Clamp(Mathf.FloorToInt(relX * _seriesA.Count), 0, _seriesA.Count - 1);
            }
            else
            {
                idx = Mathf.Clamp(Mathf.RoundToInt(relX * (_seriesA.Count - 1)), 0, _seriesA.Count - 1);
            }

            bool changed = idx != _hoveredIndex;
            _hoveredIndex = idx;
            if (changed) MarkDirtyRepaint();
            OnHoverPointChanged?.Invoke(_hoveredIndex, evt.position);
        }

        private void HandlePointerLeave(PointerLeaveEvent evt)
        {
            if (_hoveredIndex != -1)
            {
                _hoveredIndex = -1;
                MarkDirtyRepaint();
            }
            OnHoverPointChanged?.Invoke(-1, Vector2.zero);
        }

        private float MapY(float value, float plotTop, float plotH)
        {
            float t = Mathf.InverseLerp(_cachedMin, _cachedMax, value);
            return plotTop + plotH * (1f - t);
        }

        private float MapX(int index, float plotLeft, float plotW)
        {
            if (_seriesA.Count <= 1) return plotLeft + plotW * 0.5f;
            if (_mode == FactoryChartMode.GroupedBars)
            {
                float slotW = plotW / _seriesA.Count;
                return plotLeft + slotW * (index + 0.5f);
            }
            return plotLeft + plotW * ((float)index / (_seriesA.Count - 1));
        }

        private void OnGenerateVisualContent(MeshGenerationContext mgc)
        {
            float w = contentRect.width;
            float h = contentRect.height;
            if (w <= PadLeft + PadRight + 4f || h <= PadTop + PadBottom + 4f) return;

            float plotLeft = PadLeft;
            float plotTop = PadTop;
            float plotW = w - PadLeft - PadRight;
            float plotH = h - PadTop - PadBottom;

            var p = mgc.painter2D;

            // 1. Horizontal gridlines (top, mid, bottom)
            p.lineWidth = 1f;
            p.strokeColor = new Color(1f, 1f, 1f, 0.08f);
            for (int g = 0; g <= 2; g++)
            {
                float gy = plotTop + plotH * (g * 0.5f);
                p.BeginPath();
                p.MoveTo(new Vector2(plotLeft, gy));
                p.LineTo(new Vector2(plotLeft + plotW, gy));
                p.Stroke();
            }

            if (_seriesA.Count == 0) return;

            // Highlight zero baseline if range crosses 0
            if (_cachedMin < 0f && _cachedMax > 0f)
            {
                float zy = MapY(0f, plotTop, plotH);
                p.lineWidth = 1.1f;
                p.strokeColor = new Color(1f, 1f, 1f, 0.24f);
                p.BeginPath();
                p.MoveTo(new Vector2(plotLeft, zy));
                p.LineTo(new Vector2(plotLeft + plotW, zy));
                p.Stroke();
            }

            if (_mode == FactoryChartMode.DualLine)
            {
                DrawLineSeries(p, _seriesA, _colorA, plotLeft, plotTop, plotW, plotH, fillArea: true);
                if (_seriesB.Count == _seriesA.Count)
                {
                    DrawLineSeries(p, _seriesB, _colorB, plotLeft, plotTop, plotW, plotH, fillArea: false);
                }
            }
            else
            {
                DrawGroupedBars(p, plotLeft, plotTop, plotW, plotH);
            }

            // Hover crosshair & point highlights
            if (_hoveredIndex >= 0 && _hoveredIndex < _seriesA.Count)
            {
                float hx = MapX(_hoveredIndex, plotLeft, plotW);
                p.lineWidth = 1.2f;
                p.strokeColor = new Color(0.95f, 0.76f, 0.18f, 0.75f);
                p.BeginPath();
                p.MoveTo(new Vector2(hx, plotTop));
                p.LineTo(new Vector2(hx, plotTop + plotH));
                p.Stroke();

                DrawDot(p, hx, MapY(_seriesA[_hoveredIndex], plotTop, plotH), 4.2f, _colorA);
                if (_seriesB.Count == _seriesA.Count)
                {
                    DrawDot(p, hx, MapY(_seriesB[_hoveredIndex], plotTop, plotH), 3.8f, _colorB);
                }
                if (_seriesC.Count == _seriesA.Count)
                {
                    DrawDot(p, hx, MapY(_seriesC[_hoveredIndex], plotTop, plotH), 3.6f, _colorC);
                }
            }
        }

        private void DrawLineSeries(Painter2D p, List<float> values, Color color, float plotLeft, float plotTop, float plotW, float plotH, bool fillArea)
        {
            int count = values.Count;
            if (count == 0) return;

            if (count == 1)
            {
                float x = MapX(0, plotLeft, plotW);
                float y = MapY(values[0], plotTop, plotH);
                DrawDot(p, x, y, 4.2f, color);
                return;
            }

            if (fillArea)
            {
                float baseY = _cachedMin < 0f && _cachedMax > 0f
                    ? MapY(0f, plotTop, plotH)
                    : plotTop + plotH;

                p.fillColor = new Color(color.r, color.g, color.b, 0.16f);
                p.BeginPath();
                p.MoveTo(new Vector2(MapX(0, plotLeft, plotW), baseY));
                for (int i = 0; i < count; i++)
                {
                    p.LineTo(new Vector2(MapX(i, plotLeft, plotW), MapY(values[i], plotTop, plotH)));
                }
                p.LineTo(new Vector2(MapX(count - 1, plotLeft, plotW), baseY));
                p.ClosePath();
                p.Fill();
            }

            p.lineWidth = 2.1f;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            p.strokeColor = color;
            p.BeginPath();
            for (int i = 0; i < count; i++)
            {
                var pt = new Vector2(MapX(i, plotLeft, plotW), MapY(values[i], plotTop, plotH));
                if (i == 0) p.MoveTo(pt);
                else p.LineTo(pt);
            }
            p.Stroke();

            if (count <= 20)
            {
                for (int i = 0; i < count; i++)
                {
                    DrawDot(p, MapX(i, plotLeft, plotW), MapY(values[i], plotTop, plotH), 2.5f, color);
                }
            }
        }

        private void DrawGroupedBars(Painter2D p, float plotLeft, float plotTop, float plotW, float plotH)
        {
            int count = _seriesA.Count;
            if (count == 0) return;

            float slotW = plotW / count;
            float groupW = Mathf.Min(slotW * 0.72f, 28f);
            float barW = _seriesB.Count == count ? Mathf.Max(3f, (groupW - 2f) * 0.5f) : Mathf.Max(4f, groupW);
            float zeroY = MapY(0f, plotTop, plotH);

            for (int i = 0; i < count; i++)
            {
                float cx = plotLeft + slotW * (i + 0.5f);

                if (i == _hoveredIndex)
                {
                    p.fillColor = new Color(1f, 1f, 1f, 0.06f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(plotLeft + slotW * i, plotTop));
                    p.LineTo(new Vector2(plotLeft + slotW * (i + 1), plotTop));
                    p.LineTo(new Vector2(plotLeft + slotW * (i + 1), plotTop + plotH));
                    p.LineTo(new Vector2(plotLeft + slotW * i, plotTop + plotH));
                    p.ClosePath();
                    p.Fill();
                }

                float ax = _seriesB.Count == count ? cx - barW - 1f : cx - barW * 0.5f;
                DrawBarRect(p, ax, barW, zeroY, MapY(_seriesA[i], plotTop, plotH), _colorA);

                if (_seriesB.Count == count)
                {
                    DrawBarRect(p, cx + 1f, barW, zeroY, MapY(_seriesB[i], plotTop, plotH), _colorB);
                }
            }

            if (_seriesC.Count == count)
            {
                DrawLineSeries(p, _seriesC, _colorC, plotLeft, plotTop, plotW, plotH, fillArea: false);
            }
        }

        private static void DrawBarRect(Painter2D p, float x, float width, float y0, float y1, Color color)
        {
            float top = Mathf.Min(y0, y1);
            float bottom = Mathf.Max(y0, y1);
            if (bottom - top < 1.5f) top = bottom - 1.5f;

            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(new Vector2(x, top));
            p.LineTo(new Vector2(x + width, top));
            p.LineTo(new Vector2(x + width, bottom));
            p.LineTo(new Vector2(x, bottom));
            p.ClosePath();
            p.Fill();
        }

        private static void DrawDot(Painter2D p, float x, float y, float radius, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.Arc(new Vector2(x, y), radius, 0f, 360f);
            p.ClosePath();
            p.Fill();

            p.strokeColor = new Color(0.08f, 0.11f, 0.14f, 0.95f);
            p.lineWidth = 1.2f;
            p.BeginPath();
            p.Arc(new Vector2(x, y), radius, 0f, 360f);
            p.ClosePath();
            p.Stroke();
        }
    }
}
