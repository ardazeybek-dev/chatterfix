using System.Runtime.InteropServices;
using ChatterFix.Core;
using ChatterFix.Core.Filtering;
using ChatterFix.Core.Native;

namespace ChatterFix.Tests;

/// <summary>
/// A held-back release must come back as the button the hook saw go down, also for
/// people who swapped the primary and secondary button in Windows. This sends real
/// input and changes a system setting, so it only runs on the build machine.
/// </summary>
public class SwappedButtonsTests
{
    private sealed class BuildMachineTheoryAttribute : TheoryAttribute
    {
        public BuildMachineTheoryAttribute()
        {
            if (Environment.GetEnvironmentVariable("CI") != "true") Skip = "Sends real mouse input; runs in CI.";
        }
    }

    /// <summary>Records every event and swallows it, so nothing on the desktop is clicked.</summary>
    private sealed class SwallowingSink : IMouseEventSink
    {
        private readonly List<(MouseButton, MouseEventKind)> _seen = [];

        public (MouseButton, MouseEventKind)[] Seen
        {
            get { lock (_seen) return [.. _seen]; }
        }

        public FilterResult Handle(in MouseEvent e)
        {
            lock (_seen) _seen.Add((e.Button, e.Kind));
            return new FilterResult(FilterAction.Suppress, FilterReason.Injected, -1);
        }
    }

    [DllImport("user32.dll")]
    private static extern int SwapMouseButton(int swap);

    [BuildMachineTheory]
    [InlineData(false, MouseButton.Left)]
    [InlineData(false, MouseButton.Right)]
    [InlineData(true, MouseButton.Left)]
    [InlineData(true, MouseButton.Right)]
    [InlineData(true, MouseButton.Middle)]
    public void AnInjectedButton_ReachesTheHookAsTheSameButton(bool swapped, MouseButton button)
    {
        int before = SwapMouseButton(swapped ? 1 : 0);
        try
        {
            var sink = new SwallowingSink();
            using var hook = new LowLevelMouseHook(sink);
            hook.Start();

            Assert.True(InputInjector.SendButton(button, MouseEventKind.Down));
            Assert.True(InputInjector.SendButton(button, MouseEventKind.Up));
            Thread.Sleep(200);

            Assert.Equal([(button, MouseEventKind.Down), (button, MouseEventKind.Up)], sink.Seen);
        }
        finally
        {
            SwapMouseButton(before);
        }
    }
}
