#nullable enable
using System;
using System.Collections.Generic;
using Android.Content;
using Android.Graphics;
using Android.Views;

namespace OpenBveAndroid
{
    public sealed class MasconOverlayView : View
    {
        private readonly Paint _panelPaint = new(PaintFlags.AntiAlias);
        private readonly Paint _btnPaint = new(PaintFlags.AntiAlias);
        private readonly Paint _borderPaint = new(PaintFlags.AntiAlias);
        private readonly Paint _textPaint = new(PaintFlags.AntiAlias);
        private readonly Paint _subTextPaint = new(PaintFlags.AntiAlias);
        private readonly Paint _speedPaint = new(PaintFlags.AntiAlias);

        private sealed class HudButton
        {
            public string Id = "";
            public string Label = "";
            public RectF Rect;
            public int ColorHex;
            public Action OnTap = () => { };
        }

        private readonly List<HudButton> _buttons = new();
        private string _pressedId = "";
        private int _lastW;
        private int _lastH;

        public MasconOverlayView(Context context) : base(context)
        {
            _panelPaint.Color = Color.Argb(150, 15, 20, 30);
            _borderPaint.Color = Color.Argb(180, 148, 163, 184);
            _borderPaint.SetStyle(Paint.Style.Stroke);
            _borderPaint.StrokeWidth = 2f;

            _textPaint.Color = Color.White;
            _textPaint.TextAlign = Paint.Align.Center;
            _textPaint.SetTypeface(Typeface.DefaultBold);

            _subTextPaint.Color = Color.ParseColor("#CBD5E1");
            _subTextPaint.TextAlign = Paint.Align.Left;

            _speedPaint.Color = Color.ParseColor("#38BDF8");
            _speedPaint.TextAlign = Paint.Align.Left;
            _speedPaint.SetTypeface(Typeface.DefaultBold);
        }

        private void RebuildButtons(int w, int h)
        {
            _buttons.Clear();
            float u = Math.Min(w, h) / 12f;
            float bw = u * 1.45f;
            float bh = u * 1.15f;
            float gap = u * 0.22f;
            float margin = u * 0.35f;

            float leftX = margin;
            float bottomY = h - margin - bh;

            _buttons.Add(new HudButton
            {
                Id = "REV",
                Label = "REV",
                Rect = new RectF(leftX, bottomY - bh - gap, leftX + bw, bottomY - gap),
                ColorHex = unchecked((int)0xAA1E3A5F),
                OnTap = () => OpenBveEngineBridge.CycleReverser()
            });
            _buttons.Add(new HudButton
            {
                Id = "HORN",
                Label = "HORN",
                Rect = new RectF(leftX + bw + gap, bottomY - bh - gap, leftX + 2 * bw + gap, bottomY - gap),
                ColorHex = unchecked((int)0xAA78350F),
                OnTap = () => OpenBveEngineBridge.TriggerHorn()
            });
            _buttons.Add(new HudButton
            {
                Id = "CAM",
                Label = "CAM",
                Rect = new RectF(leftX, bottomY, leftX + bw, bottomY + bh),
                ColorHex = unchecked((int)0xAA1E293B),
                OnTap = () => OpenBveEngineBridge.CycleCameraMode()
            });
            _buttons.Add(new HudButton
            {
                Id = "RST",
                Label = "RESET",
                Rect = new RectF(leftX + bw + gap, bottomY, leftX + 2 * bw + gap, bottomY + bh),
                ColorHex = unchecked((int)0xAA1E293B),
                OnTap = () => OpenBveEngineBridge.ResetCameraLook()
            });

            float rightX = w - margin - bw;

            _buttons.Add(new HudButton
            {
                Id = "P_UP",
                Label = "P +",
                Rect = new RectF(rightX, bottomY - bh - gap, rightX + bw, bottomY - gap),
                ColorHex = unchecked((int)0xAA065F46),
                OnTap = () => OpenBveEngineBridge.ChangePower(1)
            });
            _buttons.Add(new HudButton
            {
                Id = "P_DN",
                Label = "P -",
                Rect = new RectF(rightX, bottomY, rightX + bw, bottomY + bh),
                ColorHex = unchecked((int)0xAA064E3B),
                OnTap = () => OpenBveEngineBridge.ChangePower(-1)
            });

            float brakeX = rightX - bw - gap;
            _buttons.Add(new HudButton
            {
                Id = "B_UP",
                Label = "B +",
                Rect = new RectF(brakeX, bottomY - bh - gap, brakeX + bw, bottomY - gap),
                ColorHex = unchecked((int)0xAA9A3412),
                OnTap = () => OpenBveEngineBridge.ChangeBrake(1)
            });
            _buttons.Add(new HudButton
            {
                Id = "B_DN",
                Label = "B -",
                Rect = new RectF(brakeX, bottomY, brakeX + bw, bottomY + bh),
                ColorHex = unchecked((int)0xAA7C2D12),
                OnTap = () => OpenBveEngineBridge.ChangeBrake(-1)
            });

            float ebX = brakeX - bw - gap;
            _buttons.Add(new HudButton
            {
                Id = "EB",
                Label = "EB",
                Rect = new RectF(ebX, bottomY, ebX + bw, bottomY + bh),
                ColorHex = unchecked((int)0xCC991B1B),
                OnTap = () => OpenBveEngineBridge.ApplyEmergencyBrake()
            });
        }

        protected override void OnDraw(Canvas canvas)
        {
            base.OnDraw(canvas);
            int w = Width;
            int h = Height;
            if (w <= 0 || h <= 0) return;

            if (w != _lastW || h != _lastH)
            {
                _lastW = w;
                _lastH = h;
                RebuildButtons(w, h);
            }

            float u = Math.Min(w, h) / 12f;
            float barH = u * 0.95f;
            canvas.DrawRect(0, 0, w, barH, _panelPaint);

            _speedPaint.TextSize = u * 0.48f;
            _subTextPaint.TextSize = u * 0.32f;

            var state = OpenBveEngineBridge.GetHudState();
            canvas.DrawText($"{state.SpeedKmh:F1} km/h", u * 0.35f, barH * 0.68f, _speedPaint);
            canvas.DrawText(
                $"REV: {state.ReverserLabel}   NOTCH: {state.NotchLabel}   POS: {state.TrackPositionMeters:F0}m   CAM: {state.CameraLabel}   FPS: {state.Fps:F0}",
                u * 3.1f, barH * 0.65f, _subTextPaint);

            _textPaint.TextSize = u * 0.34f;
            foreach (var btn in _buttons)
            {
                _btnPaint.Color = btn.Id == _pressedId
                    ? Color.Argb(230, 56, 189, 248)
                    : new Color(btn.ColorHex);
                canvas.DrawRoundRect(btn.Rect, 14f, 14f, _btnPaint);
                canvas.DrawRoundRect(btn.Rect, 14f, 14f, _borderPaint);
                canvas.DrawText(btn.Label, btn.Rect.CenterX(), btn.Rect.CenterY() + _textPaint.TextSize * 0.35f, _textPaint);
            }

            PostInvalidateDelayed(50);
        }

        public override bool OnTouchEvent(MotionEvent? e)
        {
            if (e == null) return false;
            float x = e.GetX();
            float y = e.GetY();

            switch (e.ActionMasked)
            {
                case MotionEventActions.Down:
                case MotionEventActions.PointerDown:
                    foreach (var btn in _buttons)
                    {
                        if (btn.Rect.Contains(x, y))
                        {
                            _pressedId = btn.Id;
                            btn.OnTap();
                            Invalidate();
                            return true;
                        }
                    }
                    return false;

                case MotionEventActions.Up:
                case MotionEventActions.PointerUp:
                case MotionEventActions.Cancel:
                    if (!string.IsNullOrEmpty(_pressedId))
                    {
                        _pressedId = "";
                        Invalidate();
                        return true;
                    }
                    return false;
            }
            return false;
        }
    }
}
