using System;
using Android.Content;
using Android.Graphics;
using Android.Views;

namespace OpenBveAndroid
{
    public class MasconOverlayView : View
    {
        private const int MinNotch = -9;
        private const int MaxNotch = 5;
        private int currentNotch = 0;
        private bool isDraggingSlider = false;

        private readonly Paint trackPaint = new Paint(PaintFlags.AntiAlias);
        private readonly Paint handlePaint = new Paint(PaintFlags.AntiAlias);
        private readonly Paint btnPaint = new Paint(PaintFlags.AntiAlias);
        private readonly Paint textPaint = new Paint(PaintFlags.AntiAlias);

        private RectF sliderZone = new RectF();
        private readonly (string Label, string KeyCode, RectF Box)[] actionButtons;

        public event Action<string, int>? OnMasconStep;
        public event Action<string>? OnVirtualKeyPress;

        public MasconOverlayView(Context context) : base(context)
        {
            trackPaint.Color = Color.Argb(115, 20, 24, 30);
            trackPaint.SetStyle(Paint.Style.Fill);

            btnPaint.Color = Color.Argb(120, 30, 35, 45);
            btnPaint.SetStyle(Paint.Style.Fill);

            textPaint.Color = Color.White;
            textPaint.TextAlign = Paint.Align.Center;
            textPaint.FakeBoldText = true;

            actionButtons = new (string, string, RectF)[]
            {
                ("F1", "F1", new RectF()),
                ("F2", "F2", new RectF()),
                ("F3", "F3", new RectF()),
                ("F4", "F4", new RectF()),
                ("DOOR L", "F5", new RectF()),
                ("DOOR R", "F6", new RectF()),
                ("ESC", "Escape", new RectF()),
                ("REV ▲", "Up", new RectF()),
                ("REV ▼", "Down", new RectF()),
                ("HORN 1", "Return", new RectF()),
                ("HORN 2", "Add", new RectF()),
                ("ATS", "Space", new RectF())
            };
        }

        protected override void OnSizeChanged(int w, int h, int oldw, int oldh)
        {
            base.OnSizeChanged(w, h, oldw, oldh);
            float pad = 24f;

            float sliderW = Math.Max(115f, w * 0.085f);
            sliderZone = new RectF(pad, h * 0.14f, pad + sliderW, h * 0.90f);

            float topBtnW = 86f;
            float topBtnH = 54f;
            float startX = sliderZone.Right + 28f;
            for (int i = 0; i < 7; i++)
            {
                float x = startX + i * (topBtnW + 10f);
                actionButtons[i].Box.Set(x, pad, x + topBtnW, pad + topBtnH);
            }

            float rBtnW = 112f;
            float rBtnH = 66f;
            float rightX2 = w - pad;
            float rightX1 = rightX2 - rBtnW;
            float leftColX2 = rightX1 - 12f;
            float leftColX1 = leftColX2 - rBtnW;
            float bottomY = h - pad;

            actionButtons[7].Box.Set(leftColX1, bottomY - (rBtnH * 2 + 12f), leftColX2, bottomY - (rBtnH + 12f));
            actionButtons[8].Box.Set(leftColX1, bottomY - rBtnH, leftColX2, bottomY);
            actionButtons[9].Box.Set(rightX1, bottomY - (rBtnH * 2 + 12f), rightX2, bottomY - (rBtnH + 12f));
            actionButtons[10].Box.Set(rightX1, bottomY - rBtnH, rightX2, bottomY);
            actionButtons[11].Box.Set(rightX1, bottomY - (rBtnH * 3 + 24f), rightX2, bottomY - (rBtnH * 2 + 24f));
        }

        protected override void OnDraw(Canvas canvas)
        {
            base.OnDraw(canvas);
            canvas.DrawRoundRect(sliderZone, 20f, 20f, trackPaint);

            int totalSteps = MaxNotch - MinNotch;
            float innerTop = sliderZone.Top + 34f;
            float innerBottom = sliderZone.Bottom - 34f;
            float stepHeight = (innerBottom - innerTop) / totalSteps;

            textPaint.TextSize = 20f;
            for (int n = MinNotch; n <= MaxNotch; n++)
            {
                float y = innerTop + (n - MinNotch) * stepHeight;
                string label = n == -9 ? "EMG" : n < 0 ? $"B{-n}" : n == 0 ? "N" : $"P{n}";
                textPaint.Color = n == -9 ? Color.Red : n < 0 ? Color.Rgb(255, 175, 65) : n == 0 ? Color.White : Color.Rgb(90, 220, 130);
                canvas.DrawText(label, sliderZone.CenterX(), y + 7f, textPaint);
            }

            float handleY = innerTop + (currentNotch - MinNotch) * stepHeight;
            handlePaint.Color = currentNotch < 0 ? Color.Argb(220, 230, 110, 30)
                              : currentNotch > 0 ? Color.Argb(220, 35, 165, 95)
                              : Color.Argb(220, 70, 130, 220);

            var handleRect = new RectF(sliderZone.Left + 6f, handleY - 22f, sliderZone.Right - 6f, handleY + 22f);
            canvas.DrawRoundRect(handleRect, 14f, 14f, handlePaint);

            textPaint.Color = Color.White;
            textPaint.TextSize = 22f;
            string activeText = currentNotch == -9 ? "EMG" : currentNotch < 0 ? $"B{-currentNotch}" : currentNotch == 0 ? "N" : $"P{currentNotch}";
            canvas.DrawText(activeText, handleRect.CenterX(), handleRect.CenterY() + 8f, textPaint);

            textPaint.TextSize = 20f;
            foreach (var btn in actionButtons)
            {
                canvas.DrawRoundRect(btn.Box, 14f, 14f, btnPaint);
                canvas.DrawText(btn.Label, btn.Box.CenterX(), btn.Box.CenterY() + 7f, textPaint);
            }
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
                    if (x >= sliderZone.Left - 20f && x <= sliderZone.Right + 30f &&
                        y >= sliderZone.Top - 20f && y <= sliderZone.Bottom + 20f)
                    {
                        isDraggingSlider = true;
                        UpdateNotchFromTouchY(y);
                        return true;
                    }
                    foreach (var btn in actionButtons)
                    {
                        if (btn.Box.Contains(x, y))
                        {
                            PerformHapticFeedback(FeedbackConstants.KeyboardTap);
                            OnVirtualKeyPress?.Invoke(btn.KeyCode);
                            return true;
                        }
                    }
                    break;

                case MotionEventActions.Move:
                    if (isDraggingSlider)
                    {
                        UpdateNotchFromTouchY(y);
                        return true;
                    }
                    break;

                case MotionEventActions.Up:
                case MotionEventActions.Cancel:
                    if (isDraggingSlider)
                    {
                        isDraggingSlider = false;
                        return true;
                    }
                    break;
            }
            return false;
        }

        private void UpdateNotchFromTouchY(float touchY)
        {
            float innerTop = sliderZone.Top + 34f;
            float innerBottom = sliderZone.Bottom - 34f;
            float ratio = Math.Clamp((touchY - innerTop) / (innerBottom - innerTop), 0f, 1f);
            int targetNotch = MinNotch + (int)Math.Round(ratio * (MaxNotch - MinNotch));

            if (targetNotch != currentNotch)
            {
                int diff = targetNotch - currentNotch;
                currentNotch = targetNotch;
                PerformHapticFeedback(FeedbackConstants.ClockTick);

                if (currentNotch == MinNotch)
                    OnMasconStep?.Invoke("q", 1);
                else if (diff > 0)
                    OnMasconStep?.Invoke("z", diff);
                else
                    OnMasconStep?.Invoke("a", -diff);

                Invalidate();
            }
        }

        public void SyncNotchFromMouseWheel(int stepDelta)
        {
            currentNotch = Math.Clamp(currentNotch + stepDelta, MinNotch, MaxNotch);
            PostInvalidate();
        }
    }
}
