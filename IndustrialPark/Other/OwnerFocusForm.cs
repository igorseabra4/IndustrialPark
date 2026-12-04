using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace IndustrialPark;

public class OwnerFocusForm : Form
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    protected override void SetVisibleCore(bool value)
    {
        if (!value && Visible)
            ActivateOwnerIfForeground();

        base.SetVisibleCore(value);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (!e.Cancel && e.CloseReason == CloseReason.UserClosing)
            ActivateOwnerIfForeground();
    }

    private void ActivateOwnerIfForeground()
    {
        Form owner = Owner;
        if (TopLevel && IsHandleCreated && GetForegroundWindow() == Handle &&
            owner != null && owner.Visible && owner.Enabled && !owner.IsDisposed &&
            !owner.Disposing && owner.WindowState != FormWindowState.Minimized)
            owner.Activate();
    }
}
