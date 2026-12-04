using IndustrialPark;
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Xunit;

namespace IndustrialParkTest;

[CollectionDefinition("Window focus", DisableParallelization = true)]
public class WindowFocusCollection { }

[Collection("Window focus")]
public class OwnerFocusFormTests
{
    public static bool InteractiveDesktop => Environment.GetEnvironmentVariable("IP_TEST_WINDOW_FOCUS") == "1";

    [Theory(Skip = "Requires an interactive Windows desktop.", SkipUnless = nameof(InteractiveDesktop))]
    [InlineData(false)]
    [InlineData(true)]
    public void HidingOrClosingActiveChildActivatesOwnerBeforeItDisappears(bool close)
    {
        RunOnSta(() =>
        {
            using var owner = new Form();
            using var child = new HideOnCloseForm();
            owner.Show();
            child.Show(owner);
            BringToForeground(child);

            bool? ownerActiveWhenHidden = null;
            child.VisibleChanged += (_, _) =>
            {
                if (!child.Visible)
                    ownerActiveWhenHidden = GetForegroundWindow() == owner.Handle;
            };

            if (close)
                SendMessage(child.Handle, 0x0112, (IntPtr)0xF060, IntPtr.Zero);
            else
                child.Hide();

            Assert.False(child.Visible);
            Assert.False(child.IsDisposed);
            Assert.True(ownerActiveWhenHidden);
            Assert.Equal(owner.Handle, GetForegroundWindow());
        });
    }

    [Fact(Skip = "Requires an interactive Windows desktop.", SkipUnless = nameof(InteractiveDesktop))]
    public void ClosingActiveChildActivatesOwnerBeforeClosing()
    {
        RunOnSta(() =>
        {
            using var owner = new Form();
            using var child = new OwnerFocusForm();
            owner.Show();
            child.Show(owner);
            BringToForeground(child);

            bool? ownerActiveWhenClosing = null;
            child.FormClosed += (_, _) => ownerActiveWhenClosing = GetForegroundWindow() == owner.Handle;
            child.Close();

            Assert.True(child.IsDisposed);
            Assert.True(ownerActiveWhenClosing);
            Assert.Equal(owner.Handle, GetForegroundWindow());
        });
    }

    [Fact(Skip = "Requires an interactive Windows desktop.", SkipUnless = nameof(InteractiveDesktop))]
    public void ClosingInactiveChildDoesNotStealFocus()
    {
        RunOnSta(() =>
        {
            using var owner = new Form();
            using var child = new OwnerFocusForm();
            using var other = new Form();
            owner.Show();
            child.Show(owner);
            other.Show();
            BringToForeground(other);

            child.Close();

            Assert.True(child.IsDisposed);
            Assert.Equal(other.Handle, GetForegroundWindow());
        });
    }

    [Fact(Skip = "Requires an interactive Windows desktop.", SkipUnless = nameof(InteractiveDesktop))]
    public void CancelledCloseKeepsChildActive()
    {
        RunOnSta(() =>
        {
            using var owner = new Form();
            using var child = new OwnerFocusForm();
            owner.Show();
            child.Show(owner);
            child.FormClosing += (_, e) => e.Cancel = true;
            BringToForeground(child);

            child.Close();

            Assert.True(child.Visible);
            Assert.Equal(child.Handle, GetForegroundWindow());
        });
    }

    private sealed class HideOnCloseForm : OwnerFocusForm
    {
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
            else
                base.OnFormClosing(e);
        }
    }

    private static void BringToForeground(Form form)
    {
        form.Activate();
        if (GetForegroundWindow() != form.Handle)
            SetForeground(form.Handle);
        Application.DoEvents();
        Assert.Equal(form.Handle, GetForegroundWindow());
    }

    private static void SetForeground(IntPtr window)
    {
        uint foregroundThread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        uint currentThread = GetCurrentThreadId();
        bool attached = foregroundThread != 0 && foregroundThread != currentThread &&
            AttachThreadInput(currentThread, foregroundThread, true);
        try { SetForegroundWindow(window); }
        finally
        {
            if (attached)
                AttachThreadInput(currentThread, foregroundThread, false);
        }
    }

    private static void RunOnSta(Action action)
    {
        Exception failure = null;
        var thread = new Thread(() =>
        {
            IntPtr previousForeground = GetForegroundWindow();
            try { action(); }
            catch (Exception ex) { failure = ex; }
            finally
            {
                if (previousForeground != IntPtr.Zero)
                    SetForeground(previousForeground);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        if (failure != null)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint attach, uint attachTo, bool attachThreads);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
