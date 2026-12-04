using IndustrialPark.Assets;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace IndustrialPark;

public class AssetReferencePropertyGrid : PropertyGrid
{
    private ReferenceGridWindow gridWindow;
    private bool refreshPending;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (DesignMode)
            return;
        Control gridView = Controls.Cast<Control>().Single(control => control.AccessibilityObject.Role == AccessibleRole.Table);
        gridWindow = new ReferenceGridWindow(this, gridView);
        Program.ArchiveManager.AssetReferencesChanged += ReferencesChanged;
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (gridWindow != null)
            Program.ArchiveManager.AssetReferencesChanged -= ReferencesChanged;
        gridWindow?.Dispose();
        gridWindow = null;
        base.OnHandleDestroyed(e);
    }

    private void ReferencesChanged()
    {
        if (refreshPending || !IsHandleCreated || IsDisposed)
            return;
        refreshPending = true;
        BeginInvoke(() =>
        {
            refreshPending = false;
            if (!IsDisposed)
                Refresh();
        });
    }

    private static IEnumerable<GridItem> VisibleItems(GridItem parent)
    {
        foreach (GridItem item in parent.GridItems)
        {
            yield return item;
            if (item.Expanded)
                foreach (GridItem child in VisibleItems(item))
                    yield return child;
        }
    }

    private enum ReferenceState
    {
        Normal,
        NotLoaded,
        RequiredZero,
    }

    private static ReferenceState GetReferenceState(AssetID assetID, bool required) =>
        required && assetID == 0 ? ReferenceState.RequiredZero :
        AssetReferenceDisplay.IsMissing(assetID) ? ReferenceState.NotLoaded : ReferenceState.Normal;

    private ReferenceState GetReferenceState(GridItem item)
    {
        if (item.PropertyDescriptor?.Attributes[typeof(IgnoreReferenceDisplayAttribute)] != null)
            return ReferenceState.Normal;

        bool required = item.PropertyDescriptor?.Attributes[typeof(ValidReferenceRequiredAttribute)] != null;
        // TypeDescriptor merges base property attributes even when AttributeUsage.Inherited is false.
        if (required && item.PropertyDescriptor.ComponentType.GetProperty(item.PropertyDescriptor.Name) is PropertyInfo declaration)
            required = declaration.IsDefined(typeof(ValidReferenceRequiredAttribute), inherit: false);
        if (item.Value is AssetID assetID)
            return GetReferenceState(assetID, required);
        if (item.PropertyDescriptor?.PropertyType != typeof(AssetID))
            return ReferenceState.Normal;

        var path = new Stack<string>();
        for (GridItem current = item; current != null; current = current.Parent)
            if (current.PropertyDescriptor != null)
                path.Push(current.PropertyDescriptor.Name);

        ReferenceState state = ReferenceState.Normal;
        foreach (object selected in SelectedObjects)
        {
            object value = selected;
            foreach (string name in path)
            {
                if (value == null)
                    break;
                PropertyDescriptor property = TypeDescriptor.GetProperties(value)[name]
                    ?? TypeDescriptor.GetConverter(value).GetProperties(value)?[name];
                if (property == null)
                {
                    value = null;
                    break;
                }
                object owner = value is ICustomTypeDescriptor descriptor ? descriptor.GetPropertyOwner(property) : value;
                value = property.GetValue(owner);
            }
            if (value is AssetID reference)
            {
                ReferenceState currentState = GetReferenceState(reference, required);
                if (currentState == ReferenceState.RequiredZero)
                    return currentState;
                if (currentState == ReferenceState.NotLoaded)
                    state = currentState;
            }
        }
        return state;
    }

    private sealed class ReferenceGridWindow : NativeWindow, IDisposable
    {
        private readonly AssetReferencePropertyGrid owner;
        private readonly Control view;
        private readonly PropertyInfo labelWidth;
        private readonly ToolTip referenceToolTip = new();
        private readonly List<Rectangle> missingBounds = [];
        private Point? mouseLocation;

        internal ReferenceGridWindow(AssetReferencePropertyGrid owner, Control view)
        {
            this.owner = owner;
            this.view = view;
            // WinForms has no per-row paint event. Only the splitter geometry requires its internal grid view.
            labelWidth = view.GetType().GetProperty("LabelWidth", BindingFlags.Instance | BindingFlags.Public)
                ?? throw new MissingMemberException(view.GetType().FullName, "LabelWidth");
            AssignHandle(view.Handle);
            view.MouseMove += ViewMouseMove;
            view.MouseLeave += ViewMouseLeave;
        }

        public void Dispose()
        {
            view.MouseMove -= ViewMouseMove;
            view.MouseLeave -= ViewMouseLeave;
            referenceToolTip.Dispose();
            ReleaseHandle();
        }

        private void ViewMouseMove(object sender, MouseEventArgs e)
        {
            mouseLocation = e.Location;
            UpdateToolTip();
        }

        private void ViewMouseLeave(object sender, EventArgs e)
        {
            mouseLocation = null;
            UpdateToolTip();
        }

        private void UpdateToolTip()
        {
            string text = mouseLocation is Point location && missingBounds.Any(bounds => bounds.Contains(location))
                ? AssetReferenceDisplay.MissingToolTip : "";
            if (referenceToolTip.GetToolTip(view) != text)
                referenceToolTip.SetToolTip(view, text);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x000F)
            {
                using Graphics graphics = view.CreateGraphics();
                PaintReferences(graphics);
            }
            else if (m.Msg == 0x0318 && m.WParam != IntPtr.Zero)
            {
                using Graphics graphics = Graphics.FromHdc(m.WParam);
                PaintReferences(graphics);
            }
        }

        private void PaintReferences(Graphics graphics)
        {
            missingBounds.Clear();
            GridItem root = owner.SelectedGridItem;
            if (root == null)
            {
                UpdateToolTip();
                return;
            }
            while (root.Parent != null)
                root = root.Parent;
            GridItem[] items = VisibleItems(root).ToArray();
            AccessibleObject accessible = view.AccessibilityObject;
            int valueLeft = (int)labelWidth.GetValue(view);
            TextBox edit = view.Controls.OfType<TextBox>().FirstOrDefault();

            if (edit != null)
            {
                ReferenceState state = owner.GetReferenceState(owner.SelectedGridItem);
                string text = state == ReferenceState.NotLoaded ? AssetReferenceDisplay.MissingToolTip : "";
                if (referenceToolTip.GetToolTip(edit) != text)
                    referenceToolTip.SetToolTip(edit, text);
                if (state != ReferenceState.Normal)
                {
                    edit.BackColor = state == ReferenceState.RequiredZero ? Color.Red : AssetReferenceDisplay.MissingBackColor;
                    edit.ForeColor = state == ReferenceState.RequiredZero ? Color.White : AssetReferenceDisplay.MissingForeColor;
                }
                else if (edit.BackColor == AssetReferenceDisplay.MissingBackColor || edit.BackColor == Color.Red)
                {
                    edit.BackColor = owner.ViewBackColor;
                    edit.ForeColor = owner.SelectedGridItem.PropertyDescriptor?.IsReadOnly == true
                        ? owner.DisabledItemForeColor : owner.ViewForeColor;
                }
            }

            for (int index = 0; index < items.Length; index++)
            {
                GridItem item = items[index];
                Rectangle screenBounds = accessible.GetChild(index)?.Bounds ?? Rectangle.Empty;
                if (screenBounds.IsEmpty)
                    continue;
                Rectangle row = view.RectangleToClient(screenBounds);
                var valueBounds = Rectangle.Intersect(view.ClientRectangle,
                    Rectangle.FromLTRB(valueLeft + 1, row.Top, row.Right, row.Bottom));
                if (valueBounds.IsEmpty)
                    continue;

                ReferenceState state = owner.GetReferenceState(item);
                if (state == ReferenceState.Normal)
                    continue;

                if (state == ReferenceState.NotLoaded)
                    missingBounds.Add(valueBounds);
                using var background = new SolidBrush(
                    state == ReferenceState.RequiredZero ? Color.Red : AssetReferenceDisplay.MissingBackColor);
                graphics.FillRectangle(background, valueBounds);
                valueBounds.X += 2;
                valueBounds.Width -= 2;
                GridItem parent = item.Parent;
                while (parent?.GridItemType == GridItemType.Category)
                    parent = parent.Parent;
                object component = parent?.GridItemType == GridItemType.Root ? owner.SelectedObject : parent?.Value;
                if (component is ICustomTypeDescriptor descriptor)
                    component = descriptor.GetPropertyOwner(item.PropertyDescriptor);
                bool bold = component != null && item.PropertyDescriptor?.ShouldSerializeValue(component) == true;
                using var boldFont = bold ? new Font(owner.Font, owner.Font.Style | FontStyle.Bold) : null;
                TextFormatFlags format = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
                if (owner.RightToLeft == RightToLeft.Yes)
                    format |= TextFormatFlags.RightToLeft | TextFormatFlags.Right;
                TextRenderer.DrawText(graphics, accessible.GetChild(index).Value, boldFont ?? owner.Font, valueBounds,
                    state == ReferenceState.RequiredZero ? Color.White : AssetReferenceDisplay.MissingForeColor, format);
            }
            UpdateToolTip();
        }
    }
}
