using System;

namespace RoadsterRace.Game.Saves
{
    public enum GraphicsLevel { Low, Medium, High }

    /// <summary>
    /// The graphics tier in use (src/presentation/graphics.ts). Auto starts from the device and only ever steps down, one tier
    /// at a time, when frames stay slow. The step waits until no race runs, because applying it can stall a frame.
    /// </summary>
    public sealed class GraphicsTier
    {
        /// <summary>graphicsGovernor in themes.ts.</summary>
        public const double WarmupSeconds = 3, WindowSeconds = 4, FrameBudgetMs = 1000.0 / 45, IgnoredFrameMs = 250;

        private GraphicsLevel _auto;
        private GraphicsChoice _choice;
        private double _warm, _window;
        private int _frames;

        /// <param name="tablet">An iPad starts on High and a phone on Medium, as on the web.</param>
        public GraphicsTier(GraphicsChoice choice, bool tablet)
        {
            _choice = choice;
            _auto = tablet ? GraphicsLevel.High : GraphicsLevel.Medium;
        }

        public GraphicsLevel Level => _choice switch
        {
            GraphicsChoice.Auto => _auto,
            GraphicsChoice.Low => GraphicsLevel.Low,
            GraphicsChoice.Medium => GraphicsLevel.Medium,
            _ => GraphicsLevel.High,
        };

        /// <summary>Auto wants the next lower tier; <see cref="StepDown"/> applies it.</summary>
        public bool StepDownPending { get; private set; }

        /// <summary>The player's choice. A fixed tier drops a waiting step; Auto keeps the tier it had reached.</summary>
        public void Choose(GraphicsChoice choice)
        {
            _choice = choice;
            if (choice == GraphicsChoice.Auto) return;
            StepDownPending = false;
            Restart();
        }

        /// <summary>Measures again from the warm-up. Call it when the tier has been applied to the scene.</summary>
        public void Restart()
        {
            _warm = _window = 0;
            _frames = 0;
        }

        /// <summary>The time since the last drawn frame. Call it once per frame; it allocates nothing.</summary>
        public void Sample(double frameMs)
        {
            if (_choice != GraphicsChoice.Auto || !(frameMs > 0) || frameMs > IgnoredFrameMs) return;
            _warm += frameMs / 1000;
            if (_warm < WarmupSeconds) return;
            _frames++;
            _window += frameMs / 1000;
            if (_window < WindowSeconds) return;
            double mean = _window * 1000 / _frames;
            _window = 0;
            _frames = 0;
            if (mean <= FrameBudgetMs) return;
            _warm = 0;
            if (_auto > GraphicsLevel.Low) StepDownPending = true;
        }

        /// <summary>Applies a waiting step. Call it outside the countdown and the race; true when <see cref="Level"/> changed.</summary>
        public bool StepDown()
        {
            if (!StepDownPending) return false;
            StepDownPending = false;
            _auto = (GraphicsLevel)Math.Max(0, (int)_auto - 1);
            return true;
        }
    }
}
