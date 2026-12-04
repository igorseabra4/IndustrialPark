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

    private bool IsMissingReference(GridItem item)
    {
        if (item.PropertyDescriptor?.Attributes[typeof(IgnoreReferenceDisplayAttribute)] != null)
            return false;

        if (item.Value is AssetID assetID)
            return AssetReferenceDisplay.IsMissing(assetID);
        if (item.PropertyDescriptor?.PropertyType != typeof(AssetID))
            return false;

        var path = new Stack<string>();
        for (GridItem current = item; current != null; current = current.Parent)
            if (current.PropertyDescriptor != null)
                path.Push(current.PropertyDescriptor.Name);

        foreach (object selected in SelectedObjects)
        {
            object value = selected;
            foreach (string name in path)
            {
                if (value == null)
                    break;
                PropertyDescriptor property = TypeDescriptor.GetProperties(value)[name];
                if (property == null)
                {
                    value = null;
                    break;
                }
                object owner = value is ICustomTypeDescriptor descriptor ? descriptor.GetPropertyOwner(property) : value;
                value = property.GetValue(owner);
            }
            if (value is AssetID reference && AssetReferenceDisplay.IsMissing(reference))
                return true;
        }
        return false;
    }

    private sealed class ReferenceGridWindow : NativeWindow, IDisposable
    {
        private readonly AssetReferencePropertyGrid owner;
        private readonly Control view;
        private readonly PropertyInfo labelWidth;
        private readonly ToolTip referenceToolTip = new();
        private readonly List<Rectangle> missingBounds = [];

        internal ReferenceGridWindow(AssetReferencePropertyGrid owner, Control view)
        {
            this.owner = owner;
            this.view = view;
            // WinForms has no per-row paint event. Only the splitter geometry requires its internal grid view.
            labelWidth = view.GetType().GetProperty("LabelWidth", BindingFlags.Instance | BindingFlags.Public)
                ?? throw new MissingMemberException(view.GetType().FullName, "LabelWidth");
            AssignHandle(view.Handle);
            view.MouseMove += ViewMouseMove;
        }

        public void Dispose()
        {
            view.MouseMove -= ViewMouseMove;
            referenceToolTip.Dispose();
            ReleaseHandle();
        }

        private void ViewMouseMove(object sender, MouseEventArgs e)
        {
            string text = missingBounds.Any(bounds => bounds.Contains(e.Location))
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
                return;
            while (root.Parent != null)
                root = root.Parent;
            GridItem[] items = VisibleItems(root).ToArray();
            AccessibleObject accessible = view.AccessibilityObject;
            int valueLeft = (int)labelWidth.GetValue(view);
            using var background = new SolidBrush(AssetReferenceDisplay.MissingBackColor);
            TextBox edit = view.Controls.OfType<TextBox>().FirstOrDefault();

            if (edit != null)
            {
                bool missing = owner.IsMissingReference(owner.SelectedGridItem);
                string text = missing ? AssetReferenceDisplay.MissingToolTip : "";
                if (referenceToolTip.GetToolTip(edit) != text)
                    referenceToolTip.SetToolTip(edit, text);
                if (missing)
                {
                    edit.BackColor = AssetReferenceDisplay.MissingBackColor;
                    edit.ForeColor = AssetReferenceDisplay.MissingForeColor;
                }
                else if (edit.BackColor == AssetReferenceDisplay.MissingBackColor)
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
                if (valueBounds.IsEmpty || !owner.IsMissingReference(item))
                    continue;

                missingBounds.Add(valueBounds);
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
                    AssetReferenceDisplay.MissingForeColor, format);
            }
        }
    }
}
