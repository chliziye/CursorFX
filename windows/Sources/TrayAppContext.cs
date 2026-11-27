using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CursorFX
{
    public sealed class TrayAppContext : ApplicationContext
    {
        private const string AutoStartRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AutoStartValueName = "CursorFX";

        private readonly OverlayForm _overlay;
        private readonly PetForm _petForm;
        private readonly NotifyIcon _trayIcon;
        private readonly Timer _timer;
        private readonly Stopwatch _clock;
        private readonly Random _rng = new Random();
        private readonly FXState _state = new FXState();

        private double _lastFrameTime;
        private int _lastMouseX;
        private int _lastMouseY;
        private bool _wasLeftDown;
        private bool _wasRightDown;
        private double _lastLeftRippleTime;
        private double _lastRightRippleTime;
        private bool _hadActiveFX;

        private Icon _activeIcon;
        private Icon _pausedIcon;

        public TrayAppContext()
        {
            _clock = Stopwatch.StartNew();
            _lastFrameTime = _clock.Elapsed.TotalSeconds;

            NativeMethods.POINT pt;
            if (NativeMethods.GetCursorPos(out pt))
            {
                _lastMouseX = pt.X;
                _lastMouseY = pt.Y;
            }

            _overlay = new OverlayForm();
            _overlay.Show();
            _overlay.ClearSurface();

            _petForm = new PetForm();
            _petForm.ApplyVisibility();

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

            _activeIcon = CreateSparkleIcon(true);
            _pausedIcon = CreateSparkleIcon(false);

            _trayIcon = new NotifyIcon();
            _trayIcon.Text = "CursorFX 幻彩鼠标特效";
            _trayIcon.Icon = FXSettings.Shared.Enabled ? _activeIcon : _pausedIcon;
            _trayIcon.Visible = true;
            _trayIcon.MouseClick += OnTrayIconMouseClick;

            RebuildMenu();

            _timer = new Timer();
            _timer.Interval = 16; // ~60 FPS
            _timer.Tick += OnTick;
            _timer.Start();
        }

        private void OnTrayIconMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ToggleEnabled();
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            double now = _clock.Elapsed.TotalSeconds;
            double dt = now - _lastFrameTime;
            if (dt < 0.001) dt = 0.001;
            if (dt > 0.05) dt = 0.05;
            _lastFrameTime = now;
            _state.CurrentTime = now;

            FXSettings settings = FXSettings.Shared;
            NativeMethods.POINT pt;
            bool hasCursor = NativeMethods.GetCursorPos(out pt);
            if (hasCursor)
            {
                _petForm.Tick(now, dt, pt.X, pt.Y);
            }
            else
            {
                _petForm.Tick(now, dt, _lastMouseX, _lastMouseY);
            }

            if (!settings.Enabled)
            {
                if (_hadActiveFX || _state.Trail.Count > 0 || _state.Particles.Count > 0 || _state.Ripples.Count > 0)
                {
                    _state.Trail.Clear();
                    _state.Particles.Clear();
                    _state.Ripples.Clear();
                    _hadActiveFX = false;
                    _overlay.ClearSurface();
                }
                return;
            }

            if (!hasCursor) return;

            float dx = pt.X - _lastMouseX;
            float dy = pt.Y - _lastMouseY;
            float distance = (float)Math.Sqrt(dx * dx + dy * dy);

            bool leftDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_LBUTTON) & 0x8000) != 0;
            bool rightDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_RBUTTON) & 0x8000) != 0;

            if (leftDown && !_wasLeftDown)
            {
                HandleClick(pt.X, pt.Y, false, now);
            }
            if (rightDown && !_wasRightDown)
            {
                HandleClick(pt.X, pt.Y, true, now);
            }
            _wasLeftDown = leftDown;
            _wasRightDown = rightDown;

            if (distance > 0.6f)
            {
                if (settings.ShowTrail)
                {
                    if (_state.Trail.Count > 0)
                    {
                        TrailPoint last = _state.Trail[_state.Trail.Count - 1];
                        float segDx = pt.X - last.X;
                        float segDy = pt.Y - last.Y;
                        float segDist = (float)Math.Sqrt(segDx * segDx + segDy * segDy);
                        if (segDist > 10f)
                        {
                            int steps = Math.Min((int)(segDist / 5f), 7);
                            for (int s = 1; s <= steps; s++)
                            {
                                float frac = (float)s / (float)steps;
                                _state.Trail.Add(new TrailPoint
                                {
                                    X = last.X + segDx * frac,
                                    Y = last.Y + segDy * frac,
                                    CreatedAt = now
                                });
                            }
                        }
                        else if (segDist > 1f)
                        {
                            _state.Trail.Add(new TrailPoint { X = pt.X, Y = pt.Y, CreatedAt = now });
                        }
                    }
                    else
                    {
                        _state.Trail.Add(new TrailPoint { X = pt.X, Y = pt.Y, CreatedAt = now });
                    }
                }

                if (settings.ShowParticles && distance > 7f && _state.Particles.Count < 36)
                {
                    double angle = _rng.NextDouble() * Math.PI * 2.0;
                    double driftSpeed = 12.0 + _rng.NextDouble() * 30.0;
                    float vx = (float)(Math.Cos(angle) * driftSpeed) - dx * 0.22f;
                    float vy = (float)(Math.Sin(angle) * driftSpeed) - dy * 0.22f;

                    _state.Particles.Add(new SparkParticle
                    {
                        X = pt.X + (float)(_rng.NextDouble() * 8.0 - 4.0),
                        Y = pt.Y + (float)(_rng.NextDouble() * 8.0 - 4.0),
                        Vx = vx,
                        Vy = vy,
                        CreatedAt = now,
                        Lifetime = 0.38 + _rng.NextDouble() * 0.30,
                        Radius = (float)(1.5 + _rng.NextDouble() * 1.1),
                        ColorPhase = now * 0.32 + (_rng.NextDouble() * 0.24 - 0.12),
                        IsStar = _rng.NextDouble() < 0.38
                    });
                }
            }

            _lastMouseX = pt.X;
            _lastMouseY = pt.Y;

            // Prune trail
            const double maxTrailAge = 0.24;
            for (int i = _state.Trail.Count - 1; i >= 0; i--)
            {
                if (now - _state.Trail[i].CreatedAt > maxTrailAge)
                {
                    _state.Trail.RemoveAt(i);
                }
            }
            if (_state.Trail.Count > 48)
            {
                _state.Trail.RemoveRange(0, _state.Trail.Count - 48);
            }

            // Advance & prune particles
            float damping = (float)Math.Pow(0.10, dt);
            for (int i = _state.Particles.Count - 1; i >= 0; i--)
            {
                SparkParticle p = _state.Particles[i];
                if (now - p.CreatedAt >= p.Lifetime)
                {
                    _state.Particles.RemoveAt(i);
                    continue;
                }
                p.X += p.Vx * (float)dt;
                p.Y += p.Vy * (float)dt;
                p.Vx *= damping;
                p.Vy *= damping;
                _state.Particles[i] = p;
            }

            // Prune ripples
            for (int i = _state.Ripples.Count - 1; i >= 0; i--)
            {
                if (now - _state.Ripples[i].CreatedAt >= _state.Ripples[i].Duration)
                {
                    _state.Ripples.RemoveAt(i);
                }
            }

            bool hasActiveNow = _state.Trail.Count > 0 || _state.Particles.Count > 0 || _state.Ripples.Count > 0;
            if (hasActiveNow || _hadActiveFX)
            {
                _overlay.RenderState(_state, settings);
                _hadActiveFX = hasActiveNow;
            }
        }

        private void HandleClick(int x, int y, bool isRight, double now)
        {
            FXSettings settings = FXSettings.Shared;
            if (!settings.Enabled || !settings.ShowRipples) return;

            if (isRight)
            {
                if (now - _lastRightRippleTime < 0.06) return;
                _lastRightRippleTime = now;
            }
            else
            {
                if (now - _lastLeftRippleTime < 0.06) return;
                _lastLeftRippleTime = now;
            }

            double phase = now * 0.25;
            _state.Ripples.Add(new ClickRipple
            {
                X = x,
                Y = y,
                CreatedAt = now,
                Duration = isRight ? 0.50 : 0.44,
                Kind = isRight ? RippleKind.RightClick : RippleKind.LeftClick,
                ColorPhase = phase
            });

            if (settings.ShowParticles)
            {
                SpawnBurst(x, y, now, phase);
            }
        }

        private void SpawnBurst(int x, int y, double now, double phase)
        {
            const int burstCount = 6;
            for (int i = 0; i < burstCount; i++)
            {
                double baseAngle = ((double)i / burstCount) * Math.PI * 2.0 + (_rng.NextDouble() * 0.56 - 0.28);
                double speed = 45.0 + _rng.NextDouble() * 50.0;
                _state.Particles.Add(new SparkParticle
                {
                    X = x,
                    Y = y,
                    Vx = (float)(Math.Cos(baseAngle) * speed),
                    Vy = (float)(Math.Sin(baseAngle) * speed),
                    CreatedAt = now,
                    Lifetime = 0.32 + _rng.NextDouble() * 0.20,
                    Radius = (float)(1.6 + _rng.NextDouble() * 0.9),
                    ColorPhase = phase + (double)i / burstCount,
                    IsStar = (i % 2 == 0)
                });
            }
        }

        // --- Tray Menu UI ---

        private void RebuildMenu()
        {
            FXSettings settings = FXSettings.Shared;
            ContextMenuStrip oldMenu = _trayIcon.ContextMenuStrip;
            ContextMenuStrip menu = new ContextMenuStrip();

            ToolStripMenuItem title = new ToolStripMenuItem("CursorFX 幻彩鼠标特效");
            title.Enabled = false;
            menu.Items.Add(title);

            ToolStripMenuItem toggleItem = new ToolStripMenuItem(settings.Enabled ? "暂停特效（左键托盘图标亦可切换）" : "开启特效");
            toggleItem.Click += delegate { ToggleEnabled(); };
            menu.Items.Add(toggleItem);

            menu.Items.Add(new ToolStripSeparator());

            // Dynamic Theme submenu
            ToolStripMenuItem themeMenu = new ToolStripMenuItem("动态配色：" + FXThemeHelper.GetDisplayName(settings.Theme));
            foreach (FXTheme theme in Enum.GetValues(typeof(FXTheme)))
            {
                FXTheme captured = theme;
                ToolStripMenuItem item = new ToolStripMenuItem(FXThemeHelper.GetDisplayName(captured));
                item.Checked = (settings.Theme == captured);
                item.Click += delegate
                {
                    settings.Theme = captured;
                    settings.Save();
                    RebuildMenu();
                };
                themeMenu.DropDownItems.Add(item);
            }
            menu.Items.Add(themeMenu);

            menu.Items.Add(new ToolStripSeparator());

            // Presets submenu (compact)
            FXPreset? activePreset = settings.CurrentPreset;
            string presetTitle = activePreset.HasValue
                ? "快捷风格：" + FXThemeHelper.GetPresetName(activePreset.Value)
                : "快捷风格：自定义";
            ToolStripMenuItem presetMenu = new ToolStripMenuItem(presetTitle);
            foreach (FXPreset preset in Enum.GetValues(typeof(FXPreset)))
            {
                FXPreset captured = preset;
                ToolStripMenuItem item = new ToolStripMenuItem(FXThemeHelper.GetPresetName(captured));
                item.Checked = (activePreset.HasValue && activePreset.Value == captured);
                item.Click += delegate
                {
                    settings.Enabled = true;
                    settings.ApplyPreset(captured);
                    UpdateIcon();
                    RebuildMenu();
                };
                presetMenu.DropDownItems.Add(item);
            }
            menu.Items.Add(presetMenu);

            // Individual toggles
            ToolStripMenuItem trailItem = new ToolStripMenuItem("幻彩丝绸拖尾");
            trailItem.Checked = settings.ShowTrail;
            trailItem.Click += delegate
            {
                settings.ShowTrail = !settings.ShowTrail;
                if (!settings.ShowTrail) _state.Trail.Clear();
                settings.Save();
                RebuildMenu();
            };
            menu.Items.Add(trailItem);

            ToolStripMenuItem particleItem = new ToolStripMenuItem("幻彩星尘粒子");
            particleItem.Checked = settings.ShowParticles;
            particleItem.Click += delegate
            {
                settings.ShowParticles = !settings.ShowParticles;
                if (!settings.ShowParticles) _state.Particles.Clear();
                settings.Save();
                RebuildMenu();
            };
            menu.Items.Add(particleItem);

            ToolStripMenuItem rippleItem = new ToolStripMenuItem("玻璃点击涟漪");
            rippleItem.Checked = settings.ShowRipples;
            rippleItem.Click += delegate
            {
                settings.ShowRipples = !settings.ShowRipples;
                if (!settings.ShowRipples) _state.Ripples.Clear();
                settings.Save();
                RebuildMenu();
            };
            menu.Items.Add(rippleItem);

            // Scale submenu
            ToolStripMenuItem scaleMenu = new ToolStripMenuItem("特效尺寸：" + FXThemeHelper.GetScaleName(settings.Scale));
            foreach (FXScale sc in Enum.GetValues(typeof(FXScale)))
            {
                FXScale captured = sc;
                ToolStripMenuItem item = new ToolStripMenuItem(FXThemeHelper.GetScaleName(captured));
                item.Checked = (settings.Scale == captured);
                item.Click += delegate
                {
                    settings.Scale = captured;
                    settings.Save();
                    RebuildMenu();
                };
                scaleMenu.DropDownItems.Add(item);
            }
            menu.Items.Add(scaleMenu);

            menu.Items.Add(new ToolStripSeparator());

            // Desktop Pet section
            ToolStripMenuItem petToggleItem = new ToolStripMenuItem("显示小黄鸭桌宠");
            petToggleItem.Checked = settings.ShowPet;
            petToggleItem.Click += delegate
            {
                settings.ShowPet = !settings.ShowPet;
                settings.Save();
                _petForm.ApplyVisibility();
                RebuildMenu();
            };
            menu.Items.Add(petToggleItem);

            ToolStripMenuItem petModeMenu = new ToolStripMenuItem("宠物模式：" + FXThemeHelper.GetPetModeName(settings.PetMode));
            foreach (PetMode mode in Enum.GetValues(typeof(PetMode)))
            {
                PetMode captured = mode;
                ToolStripMenuItem item = new ToolStripMenuItem(FXThemeHelper.GetPetModeName(captured));
                item.Checked = (settings.PetMode == captured);
                item.Click += delegate
                {
                    settings.ShowPet = true;
                    settings.PetMode = captured;
                    settings.Save();
                    _petForm.ApplyVisibility();
                    _petForm.ApplyModeChange();
                    RebuildMenu();
                };
                petModeMenu.DropDownItems.Add(item);
            }
            menu.Items.Add(petModeMenu);

            ToolStripMenuItem petSizeMenu = new ToolStripMenuItem("宠物大小：" + FXThemeHelper.GetPetSizeName(settings.PetSize));
            foreach (PetSize sz in Enum.GetValues(typeof(PetSize)))
            {
                PetSize captured = sz;
                ToolStripMenuItem item = new ToolStripMenuItem(FXThemeHelper.GetPetSizeName(captured));
                item.Checked = (settings.PetSize == captured);
                item.Click += delegate
                {
                    settings.PetSize = captured;
                    settings.Save();
                    _petForm.ApplySizeChange();
                    RebuildMenu();
                };
                petSizeMenu.DropDownItems.Add(item);
            }
            menu.Items.Add(petSizeMenu);

            ToolStripMenuItem chatFreqMenu = new ToolStripMenuItem("百炼偶尔说话：" + FXThemeHelper.GetPetChatFreqName(settings.PetChatFreq));
            foreach (PetChatFrequency freq in Enum.GetValues(typeof(PetChatFrequency)))
            {
                PetChatFrequency captured = freq;
                ToolStripMenuItem item = new ToolStripMenuItem(FXThemeHelper.GetPetChatFreqName(captured));
                item.Checked = (settings.PetChatFreq == captured);
                item.Click += delegate
                {
                    settings.PetChatFreq = captured;
                    settings.Save();
                    _petForm.ApplyChatFreqChange();
                    RebuildMenu();
                };
                chatFreqMenu.DropDownItems.Add(item);
            }
            menu.Items.Add(chatFreqMenu);

            ToolStripMenuItem speakNowItem = new ToolStripMenuItem("让小鸭现在说一句");
            speakNowItem.Click += delegate
            {
                if (!settings.ShowPet)
                {
                    settings.ShowPet = true;
                    settings.Save();
                    _petForm.ApplyVisibility();
                    RebuildMenu();
                }
                _petForm.SpeakNowFromMenu();
            };
            menu.Items.Add(speakNowItem);

            ToolStripMenuItem configAgentItem = new ToolStripMenuItem("配置百炼 API…" + PetAgentClient.Shared.GetStatusBadgeText());
            configAgentItem.Click += delegate
            {
                PetAgentClient.Shared.OpenConfigInEditor();
            };
            menu.Items.Add(configAgentItem);

            menu.Opening += delegate
            {
                configAgentItem.Text = "配置百炼 API…" + PetAgentClient.Shared.GetStatusBadgeText();
            };

            menu.Items.Add(new ToolStripSeparator());

            // Auto-start toggle
            ToolStripMenuItem autoStartItem = new ToolStripMenuItem("开机自动启动");
            autoStartItem.Checked = IsAutoStartEnabled();
            autoStartItem.Click += delegate
            {
                SetAutoStart(!IsAutoStartEnabled());
                RebuildMenu();
            };
            menu.Items.Add(autoStartItem);

            // Windows pointer settings shortcut
            ToolStripMenuItem winPointerItem = new ToolStripMenuItem("打开 Windows 系统指针外观设置…");
            winPointerItem.Click += delegate
            {
                try
                {
                    Process.Start(new ProcessStartInfo("ms-settings:easeofaccess-mousepointer") { UseShellExecute = true });
                }
                catch
                {
                    // Fallback to classic mouse control panel
                    try { Process.Start(new ProcessStartInfo("main.cpl") { UseShellExecute = true }); } catch { }
                }
            };
            menu.Items.Add(winPointerItem);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem quitItem = new ToolStripMenuItem("退出 CursorFX");
            quitItem.Click += delegate { ExitApp(); };
            menu.Items.Add(quitItem);

            _trayIcon.ContextMenuStrip = menu;
            if (oldMenu != null) oldMenu.Dispose();
        }

        private void ToggleEnabled()
        {
            FXSettings.Shared.Enabled = !FXSettings.Shared.Enabled;
            FXSettings.Shared.Save();
            UpdateIcon();
            RebuildMenu();
        }

        private void UpdateIcon()
        {
            _trayIcon.Icon = FXSettings.Shared.Enabled ? _activeIcon : _pausedIcon;
        }

        private static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AutoStartRegKey, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(AutoStartValueName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        private static void SetAutoStart(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(AutoStartRegKey))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        key.SetValue(AutoStartValueName, "\"" + Application.ExecutablePath + "\"");
                    }
                    else
                    {
                        key.DeleteValue(AutoStartValueName, false);
                    }
                }
            }
            catch
            {
                // Ignore permission errors
            }
        }

        private static Icon CreateSparkleIcon(bool active)
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                Color c1 = active ? Color.FromArgb(255, 56, 214, 255) : Color.FromArgb(140, 160, 175, 190);
                Color c2 = active ? Color.FromArgb(255, 185, 110, 255) : Color.FromArgb(120, 140, 155, 170);

                using (LinearGradientBrush brush = new LinearGradientBrush(new Rectangle(0, 0, 32, 32), c1, c2, 45f))
                {
                    PointF[] star = new PointF[8];
                    for (int i = 0; i < 8; i++)
                    {
                        double angle = i * Math.PI / 4.0;
                        float rad = (i % 2 == 0) ? 14f : 4.2f;
                        star[i] = new PointF(16f + (float)(Math.Cos(angle) * rad), 16f + (float)(Math.Sin(angle) * rad));
                    }
                    g.FillPolygon(brush, star);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            _petForm.HandleDisplaySettingsChanged();
        }

        private void ExitApp()
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            _timer.Stop();
            _petForm.Close();
            _petForm.Dispose();
            _overlay.ClearSurface();
            _overlay.Close();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            if (_activeIcon != null) _activeIcon.Dispose();
            if (_pausedIcon != null) _pausedIcon.Dispose();
            ExitThread();
        }
    }
}
