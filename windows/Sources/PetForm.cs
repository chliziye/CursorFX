using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace CursorFX
{
    internal enum PetBehavior
    {
        Idle,
        Walk,
        Run,
        Happy,
        Eat,
        Roll,
        Stretch,
        Bark,
        Curious,
        Yawn,
        Sleep,
        Drag,
        Fall
    }

    internal enum PetEmoteKind
    {
        Heart,
        Zzz,
        Star,
        Note,
        Question
    }

    internal struct PetEmote
    {
        public PetEmoteKind Kind;
        public float OffsetX;
        public float OffsetY;
        public float Vx;
        public float Vy;
        public double CreatedAt;
        public double Lifetime;
        public float Scale;
    }

    /// <summary>
    /// 100% click-through, per-pixel-alpha transparent desktop duck pet ("小黄鸭", 12 poses)
    /// with occasional low-frequency Alibaba Cloud Bailian AI one-liners.
    /// </summary>
    public sealed class PetForm : Form
    {
        private readonly Dictionary<string, Bitmap> _sprites = new Dictionary<string, Bitmap>();
        private readonly List<PetEmote> _emotes = new List<PetEmote>(20);
        private readonly Random _rng = new Random();

        private PetBehavior _behavior = PetBehavior.Idle;
        private double _now;
        private double _stateStartTime;
        private double _stateDuration = 2.0;
        private double _nextDecisionTime = 2.4;
        private double _lastActivityTime;
        private double _lastZzzTime;
        private double _lastCuriousTime = -20.0;
        private double _lastEatSparkTime;

        // Occasional Bailian AI speech scheduling & AFK guard
        private double _nextChatTime;
        private int _lastUserMouseX;
        private int _lastUserMouseY;
        private double _lastUserMoveTime;
        private double _activeSessionStart;
        private string _bubbleText;
        private double _bubbleStartTime = -20.0;
        private double _bubbleDuration = 6.5;

        // World coordinates of the duck's bottom-center foot point (Windows Y-down)
        private float _posX;
        private float _posY;
        private float _targetX;
        private bool _facingRight = true;

        // Drag & gravity bounce physics
        private float _fallVelocityY;
        private double _landSquashStart = -10.0;
        private float _dragTiltDeg;
        private float _targetDragTiltDeg;
        private bool _isMouseDown;
        private bool _isDragging;
        private Point _dragStartMouse;
        private Point _lastDragMouse;
        private double _lastDragTime;
        private float _dragStartFootX;
        private float _dragStartFootY;

        private Bitmap _frameBuffer;
        private double _lastRenderTime;

        private int WindowWidth
        {
            get { return (int)Math.Round(Math.Max(224f, FXThemeHelper.GetPetSpriteSide(FXSettings.Shared.PetSize) + 56f)); }
        }

        private int WindowHeight
        {
            get { return (int)Math.Round(FXThemeHelper.GetPetSpriteSide(FXSettings.Shared.PetSize) + 70f); }
        }

        public PetForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;

            PetAgentClient.Shared.EnsureConfigFileExists();
            LoadSprites();
            ResetToDefaultFloorPosition();
            ScheduleInitialChat();

            Bounds = new Rectangle(
                (int)Math.Round(_posX - WindowWidth * 0.5f),
                (int)Math.Round(_posY - (WindowHeight - 6f)),
                WindowWidth,
                WindowHeight
            );
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                            | NativeMethods.WS_EX_TOPMOST
                            | NativeMethods.WS_EX_TOOLWINDOW
                            | NativeMethods.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        // Keep speech bubble and padding 100% click-through; only the duck body accepts drag!
        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x0084;
            const int HTTRANSPARENT = -1;
            const int HTCLIENT = 1;

            if (m.Msg == WM_NCHITTEST && !_isDragging)
            {
                int lp = m.LParam.ToInt32();
                int sx = (short)(lp & 0xFFFF);
                int sy = (short)((lp >> 16) & 0xFFFF);
                float side = FXThemeHelper.GetPetSpriteSide(FXSettings.Shared.PetSize);
                float halfW = side * 0.43f;
                bool onDuck = (sx >= _posX - halfW && sx <= _posX + halfW
                            && sy >= _posY - side * 0.96f && sy <= _posY + 2f);
                m.Result = new IntPtr(onDuck ? HTCLIENT : HTTRANSPARENT);
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _isMouseDown = true;
                _isDragging = false;
                _dragStartMouse = Cursor.Position;
                _lastDragMouse = _dragStartMouse;
                _lastDragTime = _now;
                _dragStartFootX = _posX;
                _dragStartFootY = _posY;
                Capture = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_isMouseDown) return;

            Point mouse = Cursor.Position;
            float dx = mouse.X - _dragStartMouse.X;
            float dy = mouse.Y - _dragStartMouse.Y;

            if (!_isDragging && Math.Sqrt(dx * dx + dy * dy) > 3.0)
            {
                _isDragging = true;
                _behavior = PetBehavior.Drag;
                _stateStartTime = _now;
                _lastActivityTime = _now;
                _dragTiltDeg = 0f;
                _targetDragTiltDeg = 0f;
                _lastRenderTime = 0.0;
            }

            if (_isDragging)
            {
                double dt = Math.Max(_now - _lastDragTime, 0.008);
                float vx = (float)((mouse.X - _lastDragMouse.X) / dt);
                _lastDragMouse = mouse;
                _lastDragTime = _now;

                _posX = _dragStartFootX + dx;
                _posY = _dragStartFootY + dy;
                _targetDragTiltDeg = Clamp(-vx * 0.015f, -18f, 18f);
                if (Math.Abs(vx) > 45f)
                {
                    _facingRight = vx > 0f;
                }
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && _isMouseDown)
            {
                Capture = false;
                _isMouseDown = false;
                if (_isDragging)
                {
                    _isDragging = false;
                    EndDrag();
                }
            }
        }

        private void EndDrag()
        {
            _lastActivityTime = _now;
            Rectangle wa = CurrentScreen().WorkingArea;
            float side = FXThemeHelper.GetPetSpriteSide(FXSettings.Shared.PetSize);
            float minX, maxX;
            GetActiveHorizontalBounds(wa, side * 0.45f, out minX, out maxX);
            _posX = Clamp(_posX, minX, maxX);

            if (FXSettings.Shared.PetMode == PetMode.Stay)
            {
                _posY = Clamp(_posY, wa.Top + side, wa.Bottom);
                FXSettings.Shared.HasSavedPetPos = true;
                FXSettings.Shared.SavedPetX = _posX;
                FXSettings.Shared.SavedPetY = _posY;
                FXSettings.Shared.Save();
                _behavior = PetBehavior.Idle;
                _stateStartTime = _now;
                _landSquashStart = _now;
                _nextDecisionTime = _now + 2.5 + _rng.NextDouble() * 2.5;
            }
            else if (_posY < wa.Bottom - 3f)
            {
                _behavior = PetBehavior.Fall;
                _fallVelocityY = 0f;
                _stateStartTime = _now;
            }
            else
            {
                _posY = wa.Bottom;
                _behavior = PetBehavior.Idle;
                _stateStartTime = _now;
                _landSquashStart = _now;
                _nextDecisionTime = _now + 2.0 + _rng.NextDouble() * 2.0;
            }
            _lastRenderTime = 0.0;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_frameBuffer != null)
                {
                    _frameBuffer.Dispose();
                    _frameBuffer = null;
                }
                foreach (KeyValuePair<string, Bitmap> kv in _sprites)
                {
                    if (kv.Value != null) kv.Value.Dispose();
                }
                _sprites.Clear();
            }
            base.Dispose(disposing);
        }

        // --- Asset Loading (12 Hatted Yellow Duck Poses) ---

        private void LoadSprites()
        {
            string[] names = new string[]
            {
                "idle", "walk1", "walk2", "run",
                "happy", "eat", "roll", "stretch",
                "bark", "curious", "yawn", "sleep"
            };
            Assembly asm = Assembly.GetExecutingAssembly();

            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                string resName = "CursorFX.Pet." + name + ".png";
                using (Stream stream = asm.GetManifestResourceStream(resName))
                {
                    if (stream != null)
                    {
                        using (Bitmap raw = new Bitmap(stream))
                        {
                            _sprites[name] = CloneToPremultiplied(raw);
                        }
                    }
                }
            }
        }

        private static Bitmap CloneToPremultiplied(Bitmap source)
        {
            Bitmap bmp = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(source, 0, 0, source.Width, source.Height);
            }
            return bmp;
        }

        // --- Screen & Placement Helpers ---

        private Screen CurrentScreen(int? x = null, int? y = null)
        {
            int px = x.HasValue ? x.Value : (int)Math.Round(_posX);
            int py = y.HasValue ? y.Value : (int)Math.Round(_posY - 20f);
            return Screen.FromPoint(new Point(px, py));
        }

        private static void GetActiveHorizontalBounds(Rectangle wa, float margin, out float minX, out float maxX)
        {
            minX = wa.Left + margin;
            maxX = Math.Max(minX, wa.Left + wa.Width * 0.5f - margin);
        }

        public void ResetToDefaultFloorPosition()
        {
            FXSettings settings = FXSettings.Shared;
            float side = FXThemeHelper.GetPetSpriteSide(settings.PetSize);
            if (settings.PetMode == PetMode.Stay && settings.HasSavedPetPos)
            {
                Screen scr = CurrentScreen((int)Math.Round(settings.SavedPetX), (int)Math.Round(settings.SavedPetY));
                Rectangle wa = scr.WorkingArea;
                float minX, maxX;
                GetActiveHorizontalBounds(wa, side * 0.45f, out minX, out maxX);
                _posX = Clamp(settings.SavedPetX, minX, maxX);
                _posY = Clamp(settings.SavedPetY, wa.Top + side, wa.Bottom);
            }
            else
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                float minX, maxX;
                GetActiveHorizontalBounds(wa, side * 0.55f, out minX, out maxX);
                _posX = Clamp(wa.Left + Math.Max(130f, side * 1.7f), minX, maxX);
                _posY = wa.Bottom;
            }
            _targetX = _posX;
            _behavior = PetBehavior.Idle;
            _stateStartTime = _now;
            _lastActivityTime = _now;
            _nextDecisionTime = _now + 2.4;
        }

        public void HandleDisplaySettingsChanged()
        {
            Rectangle wa = CurrentScreen().WorkingArea;
            float side = FXThemeHelper.GetPetSpriteSide(FXSettings.Shared.PetSize);
            float minX, maxX;
            GetActiveHorizontalBounds(wa, side * 0.55f, out minX, out maxX);
            _posX = Clamp(_posX, minX, maxX);
            if (FXSettings.Shared.PetMode != PetMode.Stay)
            {
                _posY = wa.Bottom;
            }
            else
            {
                _posY = Clamp(_posY, wa.Top + side, wa.Bottom);
            }
            _lastRenderTime = 0.0;
        }

        public void ApplyVisibility()
        {
            if (FXSettings.Shared.ShowPet)
            {
                if (!Visible) Show();
                _lastRenderTime = 0.0;
            }
            else
            {
                if (Visible) Hide();
                _bubbleText = null;
            }
        }

        public void ApplyModeChange()
        {
            _lastActivityTime = _now;
            if (_behavior == PetBehavior.Sleep && FXSettings.Shared.PetMode == PetMode.Follow)
            {
                StartStretch(_now);
            }
            else
            {
                _nextDecisionTime = _now + 0.8;
            }
            if (FXSettings.Shared.PetMode != PetMode.Stay)
            {
                float floorY = CurrentScreen().WorkingArea.Bottom;
                if (_posY < floorY - 2f)
                {
                    _behavior = PetBehavior.Fall;
                    _fallVelocityY = 0f;
                    _stateStartTime = _now;
                }
            }
            _lastRenderTime = 0.0;
        }

        public void ApplySizeChange()
        {
            _lastRenderTime = 0.0;
        }

        public void ApplyChatFreqChange()
        {
            PetChatFrequency freq = FXSettings.Shared.PetChatFreq;
            if (freq == PetChatFrequency.Off)
            {
                _nextChatTime = 0.0;
                _bubbleText = null;
            }
            else
            {
                _nextChatTime = _now + FXThemeHelper.GetNextChatIntervalSeconds(freq, _rng);
            }
            _lastRenderTime = 0.0;
        }

        private void ScheduleInitialChat()
        {
            if (FXSettings.Shared.PetChatFreq == PetChatFrequency.Off)
            {
                _nextChatTime = 0.0;
            }
            else
            {
                _nextChatTime = 40.0;
            }
        }

        public void SpeakNowFromMenu()
        {
            TriggerAgentRemark(_now, true);
        }

        private void TriggerAgentRemark(double now, bool force)
        {
            PetChatFrequency freq = FXSettings.Shared.PetChatFreq;
            if (!force && freq == PetChatFrequency.Off) return;

            if (freq != PetChatFrequency.Off)
            {
                _nextChatTime = now + FXThemeHelper.GetNextChatIntervalSeconds(freq, _rng);
            }

            int activeMins = Math.Max(1, (int)((now - _activeSessionStart) / 60.0));
            string stateDesc = GetDuckStateDescription(_behavior);

            PetAgentClient.Shared.GenerateRemarkAsync(stateDesc, activeMins, delegate(string line)
            {
                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (!FXSettings.Shared.ShowPet) return;
                        _bubbleText = line;
                        _bubbleStartTime = _now;
                        _bubbleDuration = 6.5;
                        if (_behavior == PetBehavior.Idle)
                        {
                            if (_rng.Next(2) == 0) StartBark(_now);
                            else StartCurious(_now);
                        }
                        _lastRenderTime = 0.0;
                    });
                }
                catch
                {
                    // Ignore if shutting down
                }
            });
        }

        private static string GetDuckStateDescription(PetBehavior b)
        {
            switch (b)
            {
                case PetBehavior.Idle:    return "站在屏幕底边毛茸茸地发呆";
                case PetBehavior.Walk:    return "摇摇摆摆地迈小碎步散步";
                case PetBehavior.Run:     return "扑腾小翅膀撒欢飞奔";
                case PetBehavior.Happy:   return "开心地原地蹦跶";
                case PetBehavior.Eat:     return "低头在小饭盆里吧唧吧唧干饭";
                case PetBehavior.Roll:    return "翻起毛茸茸小肚皮四脚朝天打滚";
                case PetBehavior.Stretch: return "踮脚举起小翅膀伸大懒腰";
                case PetBehavior.Bark:    return "举起小翅膀叽叽嘎嘎打招呼";
                case PetBehavior.Curious: return "歪着毛茸茸小脑袋圆眼偷瞄";
                case PetBehavior.Yawn:    return "犯困张大小粉嘴打哈欠";
                case PetBehavior.Sleep:   return "蜷成一团蒲公英黄毛球打盹";
                case PetBehavior.Drag:    return "正被主人拎在半空扑腾小翅膀";
                case PetBehavior.Fall:    return "正从半空轻盈落回地面";
                default:                  return "正在发呆";
            }
        }

        // --- Autonomous Duck Actions ---

        private void StartHappy(double now)
        {
            _behavior = PetBehavior.Happy;
            _stateStartTime = now;
            _stateDuration = 1.65;
            _lastActivityTime = now;
            SpawnEmotes(PetEmoteKind.Heart, 3, now);
        }

        private void StartEat(double now)
        {
            _behavior = PetBehavior.Eat;
            _stateStartTime = now;
            _stateDuration = 3.4;
            _lastActivityTime = now;
            _lastEatSparkTime = now - 0.3;
            SpawnEmotes(PetEmoteKind.Star, 2, now);
        }

        private void StartRoll(double now)
        {
            _behavior = PetBehavior.Roll;
            _stateStartTime = now;
            _stateDuration = 2.8;
            _lastActivityTime = now;
            SpawnEmotes(PetEmoteKind.Heart, 2, now);
        }

        private void StartStretch(double now)
        {
            _behavior = PetBehavior.Stretch;
            _stateStartTime = now;
            _stateDuration = 2.2;
            _lastActivityTime = now;
        }

        private void StartBark(double now)
        {
            _behavior = PetBehavior.Bark;
            _stateStartTime = now;
            _stateDuration = 2.0;
            _lastActivityTime = now;
            SpawnEmotes(PetEmoteKind.Note, 2, now);
        }

        private void StartCurious(double now)
        {
            _behavior = PetBehavior.Curious;
            _stateStartTime = now;
            _stateDuration = 2.1;
            _lastCuriousTime = now;
            _emotes.Add(new PetEmote
            {
                Kind = PetEmoteKind.Question,
                OffsetX = _facingRight ? 10f : -10f,
                OffsetY = 0f,
                Vx = _facingRight ? 5f : -5f,
                Vy = -20f,
                CreatedAt = now,
                Lifetime = 1.25,
                Scale = 1.0f
            });
        }

        private void StartYawnBeforeSleep(double now)
        {
            _behavior = PetBehavior.Yawn;
            _stateStartTime = now;
            _stateDuration = 2.0;
        }

        private void StartSleep(double now)
        {
            _behavior = PetBehavior.Sleep;
            _stateStartTime = now;
            _stateDuration = 14.0 + _rng.NextDouble() * 10.0;
            _lastZzzTime = now - 0.6;
        }

        private void StartZoomies(double now, Rectangle wa, float margin)
        {
            float minX, maxX;
            GetActiveHorizontalBounds(wa, margin, out minX, out maxX);
            float midX = (minX + maxX) * 0.5f;
            float span = Math.Max(30f, (maxX - minX) * 0.36f);
            if (_posX > midX)
            {
                _targetX = Clamp(minX + 12f + (float)(_rng.NextDouble() * span), minX, maxX);
            }
            else
            {
                _targetX = Clamp(maxX - 12f - (float)(_rng.NextDouble() * span), minX, maxX);
            }
            _behavior = PetBehavior.Run;
            _stateStartTime = now;
            _lastActivityTime = now;
            SpawnEmotes(PetEmoteKind.Star, 2, now);
        }

        private void SpawnEmotes(PetEmoteKind kind, int count, double now)
        {
            for (int i = 0; i < count; i++)
            {
                _emotes.Add(new PetEmote
                {
                    Kind = kind,
                    OffsetX = (float)(_rng.NextDouble() * 30.0 - 15.0),
                    OffsetY = (float)(_rng.NextDouble() * 10.0 - 6.0),
                    Vx = (float)(_rng.NextDouble() * 20.0 - 10.0),
                    Vy = -(float)(18.0 + _rng.NextDouble() * 14.0),
                    CreatedAt = now + i * 0.11,
                    Lifetime = 0.85 + _rng.NextDouble() * 0.35,
                    Scale = (float)(0.85 + _rng.NextDouble() * 0.25)
                });
            }
        }

        // --- 60 FPS Simulation & Rendering ---

        public void Tick(double now, double dt, int mouseX, int mouseY)
        {
            _now = now;
            FXSettings settings = FXSettings.Shared;
            if (!settings.ShowPet)
            {
                if (Visible) Hide();
                return;
            }
            if (!Visible) Show();
            if (!IsHandleCreated) return;

            // Track user activity for AFK guard
            float mdx = mouseX - _lastUserMouseX;
            float mdy = mouseY - _lastUserMouseY;
            if (Math.Sqrt(mdx * mdx + mdy * mdy) > 4.0)
            {
                if (now - _lastUserMoveTime > 300.0)
                {
                    _activeSessionStart = now;
                }
                _lastUserMoveTime = now;
                _lastUserMouseX = mouseX;
                _lastUserMouseY = mouseY;
            }

            float side = FXThemeHelper.GetPetSpriteSide(settings.PetSize);
            float speedFactor = Math.Max(0.75f, side / 74f);
            Rectangle wa = CurrentScreen().WorkingArea;
            float margin = side * 0.55f;

            if (settings.PetChatFreq != PetChatFrequency.Off && _nextChatTime > 0.0 && now >= _nextChatTime)
            {
                bool userActive = (now - _lastUserMoveTime) < 180.0;
                if (userActive && _behavior != PetBehavior.Sleep)
                {
                    TriggerAgentRemark(now, false);
                }
                else
                {
                    _nextChatTime = now + 45.0;
                }
            }

            switch (_behavior)
            {
                case PetBehavior.Drag:
                    _dragTiltDeg += (_targetDragTiltDeg - _dragTiltDeg) * Math.Min(1f, (float)dt * 14f);
                    _targetDragTiltDeg *= (float)Math.Pow(0.05, dt);
                    break;

                case PetBehavior.Fall:
                    float floorY = wa.Bottom;
                    _fallVelocityY += 1650f * (float)dt;
                    _posY += _fallVelocityY * (float)dt;
                    if (_posY >= floorY)
                    {
                        _posY = floorY;
                        _fallVelocityY = 0f;
                        _behavior = PetBehavior.Idle;
                        _stateStartTime = now;
                        _landSquashStart = now;
                        _nextDecisionTime = now + 2.0 + _rng.NextDouble() * 2.2;
                    }
                    break;

                case PetBehavior.Happy:
                case PetBehavior.Roll:
                case PetBehavior.Stretch:
                case PetBehavior.Bark:
                case PetBehavior.Curious:
                    if (now - _stateStartTime >= _stateDuration)
                    {
                        _behavior = PetBehavior.Idle;
                        _stateStartTime = now;
                        _nextDecisionTime = now + 2.0 + _rng.NextDouble() * 2.5;
                    }
                    break;

                case PetBehavior.Yawn:
                    if (now - _stateStartTime >= _stateDuration)
                    {
                        StartSleep(now);
                    }
                    break;

                case PetBehavior.Eat:
                    if (now - _lastEatSparkTime >= 0.85)
                    {
                        _lastEatSparkTime = now;
                        _emotes.Add(new PetEmote
                        {
                            Kind = PetEmoteKind.Star,
                            OffsetX = (_facingRight ? 9f : -9f) + (float)(_rng.NextDouble() * 12.0 - 6.0),
                            OffsetY = 6f,
                            Vx = (float)(_rng.NextDouble() * 16.0 - 8.0),
                            Vy = -(float)(16.0 + _rng.NextDouble() * 12.0),
                            CreatedAt = now,
                            Lifetime = 0.80,
                            Scale = 0.72f
                        });
                    }
                    if (now - _stateStartTime >= _stateDuration)
                    {
                        _behavior = PetBehavior.Idle;
                        _stateStartTime = now;
                        _nextDecisionTime = now + 2.2 + _rng.NextDouble() * 2.3;
                    }
                    break;

                case PetBehavior.Sleep:
                    if (now - _lastZzzTime >= 1.25)
                    {
                        _lastZzzTime = now;
                        _emotes.Add(new PetEmote
                        {
                            Kind = PetEmoteKind.Zzz,
                            OffsetX = _facingRight ? 12f : -12f,
                            OffsetY = 8f,
                            Vx = _facingRight ? 8f : -8f,
                            Vy = -16f,
                            CreatedAt = now,
                            Lifetime = 1.55,
                            Scale = (float)(0.85 + _rng.NextDouble() * 0.25)
                        });
                    }
                    if (settings.PetMode == PetMode.Follow || (now - _stateStartTime >= _stateDuration))
                    {
                        StartStretch(now);
                    }
                    break;

                case PetBehavior.Idle:
                    float dxM = mouseX - _posX;
                    float dyM = mouseY - (_posY - side * 0.5f);
                    float distM = (float)Math.Sqrt(dxM * dxM + dyM * dyM);
                    if (distM < 340f && Math.Abs(dxM) > 20f)
                    {
                        _facingRight = dxM > 0f;
                    }

                    if (distM > side * 0.45f && distM < side * 1.8f && (now - _lastCuriousTime) > 14.0 && settings.PetMode != PetMode.Follow)
                    {
                        StartCurious(now);
                        break;
                    }

                    if (settings.PetMode == PetMode.Follow)
                    {
                        Rectangle mwa = CurrentScreen(mouseX, mouseY).WorkingArea;
                        float minX, maxX;
                        GetActiveHorizontalBounds(mwa, margin, out minX, out maxX);
                        float clampedMouseX = Clamp(mouseX, minX, maxX);
                        float delta = Math.Abs(clampedMouseX - _posX);
                        if (delta > 210f)
                        {
                            _targetX = clampedMouseX;
                            _behavior = PetBehavior.Run;
                            _stateStartTime = now;
                            _lastActivityTime = now;
                        }
                        else if (delta > 70f)
                        {
                            _targetX = clampedMouseX;
                            _behavior = PetBehavior.Walk;
                            _stateStartTime = now;
                            _lastActivityTime = now;
                        }
                        else if (now >= _nextDecisionTime)
                        {
                            double r = _rng.NextDouble();
                            if (r < 0.25) StartEat(now);
                            else if (r < 0.45) StartBark(now);
                            else if (r < 0.62) StartRoll(now);
                            else _nextDecisionTime = now + 4.0 + _rng.NextDouble() * 3.0;
                        }
                    }
                    else if (settings.PetMode == PetMode.Roam)
                    {
                        if (now >= _nextDecisionTime)
                        {
                            PickNextRoamBehavior(now, wa, margin);
                        }
                    }
                    else
                    {
                        if (now >= _nextDecisionTime)
                        {
                            if (now - _lastActivityTime > 30.0)
                            {
                                StartYawnBeforeSleep(now);
                            }
                            else
                            {
                                double r = _rng.NextDouble();
                                if (r < 0.20) StartEat(now);
                                else if (r < 0.36) StartStretch(now);
                                else if (r < 0.52) StartRoll(now);
                                else if (r < 0.66) StartHappy(now);
                                else if (r < 0.78) StartBark(now);
                                else if (r < 0.88) StartCurious(now);
                                else _nextDecisionTime = now + 3.5 + _rng.NextDouble() * 2.5;
                            }
                        }
                    }
                    break;

                case PetBehavior.Walk:
                case PetBehavior.Run:
                    bool isRunning = (_behavior == PetBehavior.Run);
                    if (settings.PetMode == PetMode.Follow)
                    {
                        Rectangle mwa = CurrentScreen(mouseX, mouseY).WorkingArea;
                        float minX, maxX;
                        GetActiveHorizontalBounds(mwa, margin, out minX, out maxX);
                        float desiredX = Clamp(mouseX, minX, maxX);
                        float dist = desiredX - _posX;
                        float absDist = Math.Abs(dist);
                        if (absDist <= 62f)
                        {
                            _facingRight = (mouseX >= _posX);
                            if (isRunning && _rng.NextDouble() < 0.50)
                            {
                                StartHappy(now);
                            }
                            else
                            {
                                _behavior = PetBehavior.Idle;
                                _stateStartTime = now;
                                _nextDecisionTime = now + 3.5 + _rng.NextDouble() * 3.0;
                            }
                        }
                        else
                        {
                            if (!isRunning && absDist > 230f)
                            {
                                _behavior = PetBehavior.Run;
                                _stateStartTime = now;
                            }
                            else if (isRunning && absDist < 115f)
                            {
                                _behavior = PetBehavior.Walk;
                                _stateStartTime = now;
                            }
                            _facingRight = dist > 0f;
                            float baseSpeed = (_behavior == PetBehavior.Run) ? 190f : 102f;
                            float step = Math.Min(absDist - 56f, baseSpeed * speedFactor * (float)dt);
                            _posX += (dist > 0f ? step : -step);
                            float curFloor = CurrentScreen().WorkingArea.Bottom;
                            _posY += (curFloor - _posY) * Math.Min(1f, (float)dt * 10f);
                            _lastActivityTime = now;
                        }
                    }
                    else if (settings.PetMode == PetMode.Roam)
                    {
                        float dist = _targetX - _posX;
                        if (Math.Abs(dist) <= 4f)
                        {
                            _posX = _targetX;
                            if (isRunning)
                            {
                                double r = _rng.NextDouble();
                                if (r < 0.45) StartRoll(now);
                                else if (r < 0.80) StartHappy(now);
                                else
                                {
                                    _behavior = PetBehavior.Idle;
                                    _stateStartTime = now;
                                    _nextDecisionTime = now + 2.2 + _rng.NextDouble() * 2.3;
                                }
                            }
                            else
                            {
                                _behavior = PetBehavior.Idle;
                                _stateStartTime = now;
                                _nextDecisionTime = now + 2.0 + _rng.NextDouble() * 2.5;
                            }
                        }
                        else
                        {
                            _facingRight = dist > 0f;
                            float baseSpeed = isRunning ? 172f : 66f;
                            float step = Math.Min(Math.Abs(dist), baseSpeed * speedFactor * (float)dt);
                            _posX += (dist > 0f ? step : -step);
                            _posY = wa.Bottom;
                        }
                    }
                    else
                    {
                        _behavior = PetBehavior.Idle;
                        _stateStartTime = now;
                    }
                    break;
            }

            float emoteDamp = (float)Math.Pow(0.35, dt);
            for (int i = _emotes.Count - 1; i >= 0; i--)
            {
                PetEmote em = _emotes[i];
                if (now - em.CreatedAt >= em.Lifetime)
                {
                    _emotes.RemoveAt(i);
                    continue;
                }
                if (now >= em.CreatedAt)
                {
                    em.OffsetX += em.Vx * (float)dt;
                    em.OffsetY += em.Vy * (float)dt;
                    em.Vx *= emoteDamp;
                    _emotes[i] = em;
                }
            }

            float bubbleAlpha = 0f;
            if (_bubbleText != null)
            {
                double age = now - _bubbleStartTime;
                if (age < 0.0 || age >= _bubbleDuration)
                {
                    _bubbleText = null;
                }
                else
                {
                    double fadeIn = Math.Min(1.0, age / 0.22);
                    double fadeOut = Math.Min(1.0, (_bubbleDuration - age) / 0.50);
                    bubbleAlpha = (float)Math.Min(fadeIn, fadeOut);
                }
            }

            bool isCalm = (_behavior == PetBehavior.Idle || _behavior == PetBehavior.Sleep)
                       && bubbleAlpha == 0f
                       && (now - _landSquashStart > 0.30);
            if (isCalm && (now - _lastRenderTime) < (1.0 / 20.0))
            {
                return;
            }
            _lastRenderTime = now;

            RenderFrame(now, side, speedFactor, wa, bubbleAlpha);
        }

        private void PickNextRoamBehavior(double now, Rectangle wa, float margin)
        {
            if (now - _lastActivityTime > 30.0 && _rng.NextDouble() < 0.42)
            {
                StartYawnBeforeSleep(now);
                return;
            }

            double roll = _rng.NextDouble();
            if (roll < 0.34)
            {
                float minX, maxX;
                GetActiveHorizontalBounds(wa, margin, out minX, out maxX);
                float span = Math.Max(30f, maxX - minX);
                float candidate = _posX + (float)(_rng.NextDouble() * 440.0 - 220.0);
                if (candidate < minX || candidate > maxX)
                {
                    candidate = minX + (float)(_rng.NextDouble() * span);
                }
                _targetX = Clamp(candidate, minX, maxX);
                if (Math.Abs(_targetX - _posX) > 28f)
                {
                    _behavior = PetBehavior.Walk;
                    _stateStartTime = now;
                }
                else
                {
                    _nextDecisionTime = now + 1.8 + _rng.NextDouble() * 1.7;
                }
            }
            else if (roll < 0.46) StartZoomies(now, wa, margin);
            else if (roll < 0.62) StartEat(now);
            else if (roll < 0.74) StartRoll(now);
            else if (roll < 0.84) StartHappy(now);
            else if (roll < 0.92) StartStretch(now);
            else StartBark(now);
        }

        private void RenderFrame(double now, float side, float speedFactor, Rectangle wa, float bubbleAlpha)
        {
            string spriteKey = "idle";
            float scaleX = 1f;
            float scaleY = 1f;
            float offsetY = 0f;
            float rotDeg = 0f;
            float shadow = 1f;

            switch (_behavior)
            {
                case PetBehavior.Idle:
                {
                    spriteKey = "idle";
                    float breath = (float)Math.Sin(now * 2.5);
                    scaleY = 1f + 0.024f * breath;
                    scaleX = 1f - 0.015f * breath;
                    break;
                }
                case PetBehavior.Walk:
                {
                    double stepPhase = (now - _stateStartTime) / 0.19;
                    int stepIdx = ((int)stepPhase) % 3;
                    spriteKey = (stepIdx == 2) ? "walk2" : "walk1";
                    float bounce = (float)Math.Abs(Math.Sin(stepPhase * Math.PI));
                    offsetY = bounce * 4.0f * speedFactor;
                    scaleY = 1f + 0.028f * bounce;
                    scaleX = 1f - 0.018f * bounce;
                    rotDeg = (_facingRight ? 1f : -1f) * (float)Math.Sin(stepPhase * Math.PI) * 3.2f;
                    shadow = 1f - 0.14f * bounce;
                    break;
                }
                case PetBehavior.Run:
                {
                    double gallopPhase = (now - _stateStartTime) / 0.12;
                    spriteKey = (((int)gallopPhase) % 2 == 0) ? "run" : "walk2";
                    float bounce = (float)Math.Abs(Math.Sin(gallopPhase * Math.PI));
                    offsetY = bounce * 6.5f * speedFactor;
                    scaleX = 1.04f + 0.03f * bounce;
                    scaleY = 0.96f - 0.02f * bounce;
                    rotDeg = (_facingRight ? 1f : -1f) * (3.5f + (float)Math.Sin(gallopPhase * Math.PI) * 3.5f);
                    shadow = 1f - 0.24f * bounce;
                    break;
                }
                case PetBehavior.Happy:
                {
                    spriteKey = "happy";
                    double elapsed = now - _stateStartTime;
                    double hop1 = elapsed < 0.55 ? Math.Sin((elapsed / 0.55) * Math.PI) : 0.0;
                    double hop2 = (elapsed >= 0.60 && elapsed < 1.05)
                        ? Math.Sin(((elapsed - 0.60) / 0.45) * Math.PI) * 0.65
                        : 0.0;
                    float hop = (float)Math.Max(hop1, hop2);
                    offsetY = hop * 11.0f * speedFactor;
                    scaleY = 1f + 0.06f * hop;
                    scaleX = 1f - 0.035f * hop;
                    shadow = Math.Max(0.48f, 1f - 0.34f * hop);
                    break;
                }
                case PetBehavior.Eat:
                {
                    spriteKey = "eat";
                    float chomp = (float)Math.Sin((now - _stateStartTime) * 9.5);
                    scaleY = 1f + 0.040f * chomp;
                    scaleX = 1f - 0.022f * chomp;
                    rotDeg = (_facingRight ? 1f : -1f) * chomp * 2.2f;
                    break;
                }
                case PetBehavior.Roll:
                {
                    spriteKey = "roll";
                    float wiggle = (float)Math.Sin((now - _stateStartTime) * 5.8);
                    rotDeg = wiggle * 8.5f;
                    offsetY = Math.Abs(wiggle) * 2.2f;
                    shadow = 1.06f;
                    break;
                }
                case PetBehavior.Stretch:
                {
                    spriteKey = "stretch";
                    double p = Math.Min(1.0, (now - _stateStartTime) / Math.Max(0.1, _stateDuration));
                    float ext = (float)Math.Sin(p * Math.PI);
                    scaleY = 1f + 0.09f * ext;
                    scaleX = 1f - 0.04f * ext;
                    shadow = 0.96f - 0.06f * ext;
                    break;
                }
                case PetBehavior.Bark:
                {
                    spriteKey = "bark";
                    double t = now - _stateStartTime;
                    float bob = (float)Math.Abs(Math.Sin(t * 7.0));
                    offsetY = bob * 4.0f * speedFactor;
                    rotDeg = (_facingRight ? -1f : 1f) * (float)Math.Sin(t * 8.5) * 4.0f;
                    shadow = 1f - 0.14f * bob;
                    break;
                }
                case PetBehavior.Curious:
                {
                    spriteKey = "curious";
                    float tilt = (float)Math.Sin((now - _stateStartTime) * 2.3);
                    rotDeg = tilt * 4.5f;
                    scaleY = 1f + 0.018f * Math.Abs(tilt);
                    break;
                }
                case PetBehavior.Yawn:
                {
                    spriteKey = "yawn";
                    double p = Math.Min(1.0, (now - _stateStartTime) / Math.Max(0.1, _stateDuration));
                    float stretch = (float)Math.Sin(p * Math.PI);
                    scaleY = 1f + 0.065f * stretch;
                    scaleX = 1f - 0.035f * stretch;
                    rotDeg = (float)Math.Sin(p * Math.PI * 2.0) * 2.8f;
                    break;
                }
                case PetBehavior.Sleep:
                {
                    spriteKey = "sleep";
                    float breath = (float)Math.Sin(now * 1.4);
                    scaleY = 1f + 0.030f * breath;
                    scaleX = 1f - 0.016f * breath;
                    shadow = 1.08f;
                    break;
                }
                case PetBehavior.Drag:
                {
                    int flap = ((int)((now - _stateStartTime) / 0.14)) % 2;
                    spriteKey = (flap == 0) ? "run" : "happy";
                    float sway = (float)Math.Sin(now * 5.2) * 3.0f;
                    rotDeg = _dragTiltDeg + sway;
                    offsetY = 3f;
                    shadow = 0.16f;
                    break;
                }
                case PetBehavior.Fall:
                {
                    spriteKey = "run";
                    scaleY = 1.06f;
                    scaleX = 0.94f;
                    float heightAbove = Math.Max(0f, wa.Bottom - _posY);
                    shadow = Math.Max(0.14f, 1f - Math.Min(1f, heightAbove / 260f) * 0.86f);
                    break;
                }
            }

            double sinceLand = now - _landSquashStart;
            if (sinceLand >= 0.0 && sinceLand < 0.26)
            {
                double p = sinceLand / 0.26;
                float squash = (float)(Math.Sin(p * Math.PI) * (1.0 - p));
                scaleY *= (1f - 0.18f * squash);
                scaleX *= (1f + 0.16f * squash);
            }

            int w = WindowWidth;
            int h = WindowHeight;
            int winLeft = (int)Math.Round(_posX - w * 0.5f);
            int winTop = (int)Math.Round(_posY - (h - 6f));

            if (_frameBuffer == null || _frameBuffer.Width != w || _frameBuffer.Height != h)
            {
                if (_frameBuffer != null) _frameBuffer.Dispose();
                _frameBuffer = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            }

            using (Graphics g = Graphics.FromImage(_frameBuffer))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                float cx = w * 0.5f;
                float footY = h - 6f;

                if (shadow > 0.05f)
                {
                    float sw = side * 0.52f * shadow;
                    float sh = side * 0.11f * shadow;
                    int sa = FXThemeHelper.ClampByte((int)(0.20f * shadow * 255f));
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(sa, 36, 20, 20)))
                    {
                        g.FillEllipse(sb, cx - sw * 0.5f, footY - sh * 0.55f, sw, sh);
                    }
                }

                Bitmap sprite = null;
                if (!_sprites.TryGetValue(spriteKey, out sprite))
                {
                    _sprites.TryGetValue("idle", out sprite);
                }

                if (sprite != null)
                {
                    GraphicsState saved = g.Save();
                    g.TranslateTransform(cx, footY - offsetY);
                    if (Math.Abs(rotDeg) > 0.05f)
                    {
                        g.RotateTransform(rotDeg);
                    }
                    float flipX = _facingRight ? 1f : -1f;
                    g.ScaleTransform(flipX * scaleX, scaleY);
                    g.DrawImage(sprite, -side * 0.5f, -side, side, side);
                    g.Restore(saved);
                }

                for (int i = 0; i < _emotes.Count; i++)
                {
                    PetEmote em = _emotes[i];
                    double progress = (now - em.CreatedAt) / em.Lifetime;
                    if (progress < 0.0 || progress >= 1.0) continue;

                    double fadeIn = Math.Min(1.0, progress / 0.20);
                    double fadeOut = Math.Pow(1.0 - progress, 1.35);
                    float alpha = (float)(fadeIn * fadeOut * 0.90);
                    float ex = cx + em.OffsetX;
                    float ey = footY - side * 0.86f + em.OffsetY;

                    if (em.Kind == PetEmoteKind.Heart)
                    {
                        DrawHeart(g, ex, ey, 5.2f * em.Scale, alpha);
                    }
                    else if (em.Kind == PetEmoteKind.Star)
                    {
                        DrawSparkStar(g, ex, ey, 4.8f * em.Scale, alpha);
                    }
                    else if (em.Kind == PetEmoteKind.Zzz)
                    {
                        DrawOutlinedGlyph(g, "z", ex, ey, (float)(8.5 * em.Scale * (0.85 + 0.35 * progress)), Color.FromArgb(255, 112, 173, 250), alpha);
                    }
                    else if (em.Kind == PetEmoteKind.Note)
                    {
                        DrawOutlinedGlyph(g, "♪", ex, ey, 9.5f * em.Scale, Color.FromArgb(255, 250, 122, 143), alpha);
                    }
                    else
                    {
                        DrawOutlinedGlyph(g, "?", ex, ey, 9.5f * em.Scale, Color.FromArgb(255, 242, 140, 56), alpha);
                    }
                }

                if (_bubbleText != null && bubbleAlpha > 0.02f)
                {
                    float halfW = w * 0.5f;
                    float shiftX = 0f;
                    if (_posX - halfW < wa.Left + 6f) shiftX = (wa.Left + 6f) - (_posX - halfW);
                    else if (_posX + halfW > wa.Right - 6f) shiftX = (wa.Right - 6f) - (_posX + halfW);

                    DrawSpeechBubble(g, _bubbleText, cx, shiftX, footY - side - 5f, w, bubbleAlpha);
                }

                PushBitmap(_frameBuffer, winLeft, winTop);
            }
        }

        private static void DrawSpeechBubble(Graphics g, string text, float cx, float shiftX, float bottomY, int canvasW, float alpha)
        {
            using (Font font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;

                float maxTextW = Math.Min(canvasW - 28f, 186f);
                SizeF measured = g.MeasureString(text, font, (int)maxTextW, sf);

                float padX = 10f;
                float padY = 6f;
                float bw = Math.Min(canvasW - 8f, (float)Math.Ceiling(measured.Width) + padX * 2f);
                float bh = Math.Min(56f, (float)Math.Ceiling(measured.Height) + padY * 2f);
                float bx = Clamp(cx + shiftX - bw * 0.5f, 4f, canvasW - bw - 4f);
                float by = Math.Max(4f, bottomY - bh - 5f);
                RectangleF rect = new RectangleF(bx, by, bw, bh);
                float radius = Math.Min(12f, bh * 0.5f);

                int aBg = FXThemeHelper.ClampByte((int)(alpha * 240f));
                int aBorder = FXThemeHelper.ClampByte((int)(alpha * 108f));
                int aText = FXThemeHelper.ClampByte((int)(alpha * 255f));

                using (GraphicsPath pill = CreateRoundedRect(rect, radius))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(aBg, 255, 252, 245)))
                using (Pen border = new Pen(Color.FromArgb(aBorder, 115, 158, 204), 1f))
                using (SolidBrush tb = new SolidBrush(Color.FromArgb(aText, 61, 46, 36)))
                {
                    g.FillPath(bg, pill);
                    g.DrawPath(border, pill);

                    float tailX = Clamp(cx, bx + 12f, bx + bw - 12f);
                    PointF[] tri = new PointF[]
                    {
                        new PointF(tailX - 4.5f, by + bh - 0.5f),
                        new PointF(tailX + 4.5f, by + bh - 0.5f),
                        new PointF(tailX, by + bh + 4.5f)
                    };
                    g.FillPolygon(bg, tri);

                    RectangleF textRect = new RectangleF(rect.X + padX * 0.6f, rect.Y + padY * 0.5f, rect.Width - padX * 1.2f, rect.Height - padY);
                    g.DrawString(text, font, tb, textRect, sf);
                }
            }
        }

        private static GraphicsPath CreateRoundedRect(RectangleF r, float radius)
        {
            float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void DrawOutlinedGlyph(Graphics g, string text, float ex, float ey, float fontSize, Color color, float alpha)
        {
            using (Font font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Point))
            {
                SizeF sz = g.MeasureString(text, font);
                int aHalo = FXThemeHelper.ClampByte((int)(alpha * 235f));
                int aText = FXThemeHelper.ClampByte((int)(alpha * 255f));
                using (SolidBrush halo = new SolidBrush(Color.FromArgb(aHalo, 255, 255, 255)))
                using (SolidBrush textB = new SolidBrush(Color.FromArgb(aText, color)))
                {
                    float tx = ex - sz.Width * 0.5f;
                    float ty = ey - sz.Height * 0.5f;
                    g.DrawString(text, font, halo, tx - 1f, ty);
                    g.DrawString(text, font, halo, tx + 1f, ty);
                    g.DrawString(text, font, halo, tx, ty - 1f);
                    g.DrawString(text, font, halo, tx, ty + 1f);
                    g.DrawString(text, font, textB, tx, ty);
                }
            }
        }

        private static void DrawHeart(Graphics g, float cx, float cy, float s, float alpha)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddBezier(cx, cy + s * 0.72f, cx - s * 0.85f, cy + s * 0.32f, cx - s, cy + s * 0.02f, cx - s, cy - s * 0.25f);
                path.AddBezier(cx - s, cy - s * 0.25f, cx - s, cy - s * 0.85f, cx - s * 0.2f, cy - s * 0.88f, cx, cy - s * 0.35f);
                path.AddBezier(cx, cy - s * 0.35f, cx + s * 0.2f, cy - s * 0.88f, cx + s, cy - s * 0.85f, cx + s, cy - s * 0.25f);
                path.AddBezier(cx + s, cy - s * 0.25f, cx + s, cy + s * 0.02f, cx + s * 0.85f, cy + s * 0.32f, cx, cy + s * 0.72f);
                path.CloseFigure();

                int aFill = FXThemeHelper.ClampByte((int)(alpha * 255f));
                int aStroke = FXThemeHelper.ClampByte((int)(alpha * 215f));
                using (SolidBrush b = new SolidBrush(Color.FromArgb(aFill, 255, 112, 143)))
                using (Pen p = new Pen(Color.FromArgb(aStroke, 255, 255, 255), 1.0f))
                {
                    g.FillPath(b, path);
                    g.DrawPath(p, path);
                }
            }
        }

        private static void DrawSparkStar(Graphics g, float cx, float cy, float size, float alpha)
        {
            PointF[] pts = new PointF[8];
            for (int i = 0; i < 8; i++)
            {
                double angle = i * Math.PI / 4.0;
                float r = (i % 2 == 0) ? size : size * 0.30f;
                pts[i] = new PointF(cx + (float)(Math.Cos(angle) * r), cy + (float)(Math.Sin(angle) * r));
            }
            int a = FXThemeHelper.ClampByte((int)(alpha * 255f));
            using (SolidBrush b = new SolidBrush(Color.FromArgb(a, 255, 209, 77)))
            {
                g.FillPolygon(b, pts);
            }
        }

        private static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private void PushBitmap(Bitmap bmp, int left, int top)
        {
            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            IntPtr memDc = NativeMethods.CreateCompatibleDC(screenDc);
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;

            try
            {
                hBitmap = bmp.GetHbitmap(Color.FromArgb(0));
                oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);

                NativeMethods.POINT ptDst = new NativeMethods.POINT { X = left, Y = top };
                NativeMethods.SIZE size = new NativeMethods.SIZE { CX = bmp.Width, CY = bmp.Height };
                NativeMethods.POINT ptSrc = new NativeMethods.POINT { X = 0, Y = 0 };
                NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION
                {
                    BlendOp = NativeMethods.AC_SRC_OVER,
                    BlendFlags = 0,
                    SourceConstantAlpha = 255,
                    AlphaFormat = NativeMethods.AC_SRC_ALPHA
                };

                NativeMethods.UpdateLayeredWindow(
                    Handle,
                    screenDc,
                    ref ptDst,
                    ref size,
                    memDc,
                    ref ptSrc,
                    0,
                    ref blend,
                    NativeMethods.ULW_ALPHA
                );
            }
            finally
            {
                if (oldBitmap != IntPtr.Zero) NativeMethods.SelectObject(memDc, oldBitmap);
                if (hBitmap != IntPtr.Zero) NativeMethods.DeleteObject(hBitmap);
                NativeMethods.DeleteDC(memDc);
                NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }
    }
}
