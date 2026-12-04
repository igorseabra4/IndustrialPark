using HipHopFile;
using IndustrialPark;
using IndustrialPark.ArchiveEditors;
using IndustrialPark.Archives;
using IndustrialPark.Assets;
using Newtonsoft.Json;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using Xunit;

namespace IndustrialParkTest;

[CollectionDefinition("Asset reference display", DisableParallelization = true)]
public class AssetReferenceDisplayCollection;

[Collection("Asset reference display")]
public class AssetReferenceDisplayTests
{
    [Fact]
    public void MissingReferencesIgnoreSavedNamesAndSearchEveryOpenArchive()
    {
        RunOnSta(() =>
        {
            using var first = new ArchiveEditor(null, Platform.Unknown);
            using var second = CreateArchiveEditor();
            Program.ArchiveEditors.Add(first);
            Program.ArchiveEditors.Add(second);
            AssetID knownMissing = "saved_name";
            Program.NameRepository.Add(knownMissing, "saved_name");
            var present = new AssetCNTR("present");
            second.archive.AddNewAsset(present, second.archive.AddLayer());

            Assert.True(AssetReferenceDisplay.IsMissing(knownMissing));
            Assert.True(AssetReferenceDisplay.IsMissing((AssetID)0x12345678));
            Assert.False(AssetReferenceDisplay.IsMissing(present.assetID));
            Assert.False(AssetReferenceDisplay.IsMissing((AssetID)0));

            Program.ArchiveEditors.Remove(second);
            Program.NameRepository.Add(present.assetID, present.assetName);
            Assert.True(AssetReferenceDisplay.IsMissing(present.assetID));
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PropertyGridPaintsMissingValuesAndRestoresThemWhenReferencesBecomeAvailable(bool darkMode)
    {
        RunOnSta(() =>
        {
            Program.IsDarkMode = darkMode;
            using var archiveEditor = CreateArchiveEditor();
            Program.ArchiveEditors.Add(archiveEditor);
            var missing = new AssetCNTR("missing");
            Program.NameRepository.Add(missing.assetID, missing.assetName);
            var properties = new ReferenceProperties { Reference = missing.assetID };
            using var form = new TestForm();
            using var grid = new AssetReferencePropertyGrid { Dock = DockStyle.Fill, PropertySort = PropertySort.NoSort };
            form.Controls.Add(grid);
            grid.SelectedObject = DynamicTypeDescriptor.Create(properties);
            form.Show();
            Application.DoEvents();

            Color expected = darkMode ? Color.FromArgb(110, 95, 0) : Color.Yellow;
            Assert.Equal(expected.ToArgb(), ValueBackground(grid, nameof(ReferenceProperties.Reference)).ToArgb());
            Assert.Equal(expected.ToArgb(), ValueBackground(grid, nameof(ReferenceProperties.Unknown)).ToArgb());
            Assert.NotEqual(expected.ToArgb(), ValueBackground(grid, nameof(ReferenceProperties.Empty)).ToArgb());
            Assert.NotEqual(expected.ToArgb(), ValueBackground(grid, nameof(ReferenceProperties.Number)).ToArgb());
            Assert.NotEqual(expected.ToArgb(), ValueBackground(grid, nameof(ReferenceProperties.Ignored)).ToArgb());
            AssertGridToolTip(grid, nameof(ReferenceProperties.Reference), "Asset not found in open archives.");
            AssertGridToolTip(grid, nameof(ReferenceProperties.Empty), "");
            AssertGridToolTip(grid, nameof(ReferenceProperties.Ignored), "");
            AssertGridToolTip(grid, nameof(ReferenceProperties.Reference), "Asset not found in open archives.");

            archiveEditor.archive.AddNewAsset(missing, archiveEditor.archive.AddLayer());
            Program.ArchiveManager.NotifyAssetReferencesChanged();
            Application.DoEvents();
            Assert.NotEqual(expected.ToArgb(), ValueBackground(grid, nameof(ReferenceProperties.Reference)).ToArgb());
            AssertGridToolTip(grid, nameof(ReferenceProperties.Reference), "", movePointer: false);

            Program.ArchiveEditors.Remove(archiveEditor);
            Program.ArchiveManager.NotifyAssetReferencesChanged();
            Application.DoEvents();
            Assert.Equal(expected.ToArgb(), ValueBackground(grid, nameof(ReferenceProperties.Reference)).ToArgb());
        });
    }

    [Fact]
    public void ExpandedNestedAndArrayReferencesReceiveMissingBackgrounds()
    {
        RunOnSta(() =>
        {
            using var form = new TestForm();
            using var grid = new AssetReferencePropertyGrid { Dock = DockStyle.Fill, PropertySort = PropertySort.Categorized };
            form.Controls.Add(grid);
            grid.SelectedObject = new NestedProperties();
            form.Show();
            Application.DoEvents();
            GridItem root = grid.SelectedGridItem;
            while (root.Parent != null)
                root = root.Parent;
            var properties = root.GridItems.Cast<GridItem>().Single().GridItems;
            properties.Cast<GridItem>().Single(item => item.Label == nameof(NestedProperties.Nested)).Expanded = true;
            properties.Cast<GridItem>().Single(item => item.Label == nameof(NestedProperties.References)).Expanded = true;
            Application.DoEvents();

            Assert.Equal(Color.Yellow.ToArgb(), ValueBackground(grid, nameof(NestedReference.NestedAsset)).ToArgb());
            Assert.Equal(Color.Yellow.ToArgb(), ValueBackground(grid, "[0]").ToArgb());
            Assert.Equal(Color.Red.ToArgb(), ValueBackground(grid, nameof(NestedReference.RequiredNested)).ToArgb());
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RequiredZeroReferencesAreRedAndUpdateWhenEdited(bool darkMode)
    {
        RunOnSta(() =>
        {
            Program.IsDarkMode = darkMode;
            using var archiveEditor = CreateArchiveEditor();
            Program.ArchiveEditors.Add(archiveEditor);
            var present = new AssetCNTR("present");
            archiveEditor.archive.AddNewAsset(present, archiveEditor.archive.AddLayer());
            var properties = new RequiredReferenceProperties();
            using var form = new TestForm();
            using var grid = new AssetReferencePropertyGrid { Dock = DockStyle.Fill, PropertySort = PropertySort.NoSort };
            form.Controls.Add(grid);
            grid.SelectedObject = DynamicTypeDescriptor.Create(properties);
            form.Show();
            Application.DoEvents();

            var view = grid.Controls.Cast<Control>().Single(control => control.AccessibilityObject.Role == AccessibleRole.Table);
            var edit = view.Controls.OfType<TextBox>().Single();
            Assert.Equal(Color.Red.ToArgb(), ValueBackground(grid, nameof(RequiredReferenceProperties.Required)).ToArgb());
            Assert.Equal(Color.Red, edit.BackColor);
            Assert.NotEqual(Color.Red.ToArgb(), ValueBackground(grid, nameof(RequiredReferenceProperties.Optional)).ToArgb());
            Assert.NotEqual(Color.Red.ToArgb(), ValueBackground(grid, nameof(RequiredReferenceProperties.Ignored)).ToArgb());
            AssertGridToolTip(grid, nameof(RequiredReferenceProperties.Required), "");

            properties.Required = "not_loaded";
            grid.Refresh();
            Assert.Equal(AssetReferenceDisplay.MissingBackColor.ToArgb(),
                ValueBackground(grid, nameof(RequiredReferenceProperties.Required)).ToArgb());
            AssertGridToolTip(grid, nameof(RequiredReferenceProperties.Required), "Asset not found in open archives.", movePointer: false);

            properties.Required = present.assetID;
            grid.Refresh();
            Color normal = ValueBackground(grid, nameof(RequiredReferenceProperties.Optional));
            Assert.Equal(normal.ToArgb(), ValueBackground(grid, nameof(RequiredReferenceProperties.Required)).ToArgb());
            Assert.Equal(grid.ViewBackColor, edit.BackColor);
            AssertGridToolTip(grid, nameof(RequiredReferenceProperties.Required), "", movePointer: false);

            properties.Required = 0;
            grid.Refresh();
            Assert.Equal(Color.Red.ToArgb(), ValueBackground(grid, nameof(RequiredReferenceProperties.Required)).ToArgb());
            GridItem root = grid.SelectedGridItem;
            while (root.Parent != null)
                root = root.Parent;
            grid.SelectedGridItem = root.GridItems.Cast<GridItem>()
                .Single(item => item.Label == nameof(RequiredReferenceProperties.Optional));
            grid.Refresh();
            Assert.Equal(normal.ToArgb(), ValueBackground(grid, nameof(RequiredReferenceProperties.Optional)).ToArgb());
            Assert.Equal(grid.ViewBackColor, edit.BackColor);
        });
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ModelReferenceDisplayRespectsRequiredAndIgnoredProperties(bool trigger, bool dynamicDescriptor)
    {
        RunOnSta(() =>
        {
            EntityAsset asset = trigger
                ? new AssetTRIG("trigger", new SharpDX.Vector3(), AssetTemplate.Sphere_Trigger)
                : new AssetSIMP("simple", new SharpDX.Vector3(), AssetTemplate.Null);
            using var form = new TestForm();
            using var grid = new AssetReferencePropertyGrid { Dock = DockStyle.Fill, PropertySort = PropertySort.NoSort };
            form.Controls.Add(grid);
            grid.SelectedObject = dynamicDescriptor ? DynamicTypeDescriptor.Create(asset) : asset;
            form.Show();
            Application.DoEvents();
            GridItem root = grid.SelectedGridItem;
            while (root.Parent != null)
                root = root.Parent;
            grid.SelectedGridItem = root.GridItems.Cast<GridItem>().Single(item => item.Label == nameof(EntityAsset.Model));
            grid.Refresh();

            Color expected = trigger ? grid.ViewBackColor : Color.Red;
            Assert.Equal(expected.ToArgb(), ValueBackground(grid, nameof(EntityAsset.Model)).ToArgb());
            var view = grid.Controls.Cast<Control>().Single(control => control.AccessibilityObject.Role == AccessibleRole.Table);
            Assert.Equal(expected, view.Controls.OfType<TextBox>().Single().BackColor);
            AssertGridToolTip(grid, nameof(EntityAsset.Model), "");

            asset.Model = "missing_model";
            grid.Refresh();
            expected = trigger ? grid.ViewBackColor : Color.Yellow;
            Assert.Equal(expected.ToArgb(), ValueBackground(grid, nameof(EntityAsset.Model)).ToArgb());
            Assert.Equal(expected, view.Controls.OfType<TextBox>().Single().BackColor);
            AssertGridToolTip(grid, nameof(EntityAsset.Model),
                trigger ? "" : "Asset not found in open archives.", movePointer: false);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OverriddenReferencesDoNotInheritRequiredAttribute(bool dynamicDescriptor)
    {
        RunOnSta(() =>
        {
            var properties = new OptionalReferenceOverride();
            using var form = new TestForm();
            using var grid = new AssetReferencePropertyGrid { Dock = DockStyle.Fill, PropertySort = PropertySort.NoSort };
            form.Controls.Add(grid);
            grid.SelectedObject = dynamicDescriptor ? DynamicTypeDescriptor.Create(properties) : properties;
            form.Show();
            Application.DoEvents();

            Assert.Equal(grid.ViewBackColor.ToArgb(),
                ValueBackground(grid, nameof(OptionalReferenceOverride.Reference)).ToArgb());
            Assert.Equal(Color.Red.ToArgb(),
                ValueBackground(grid, nameof(OptionalReferenceOverride.InheritedRequired)).ToArgb());

            properties.Reference = "missing_reference";
            grid.Refresh();
            Assert.Equal(Color.Yellow.ToArgb(),
                ValueBackground(grid, nameof(OptionalReferenceOverride.Reference)).ToArgb());
            AssertGridToolTip(grid, nameof(OptionalReferenceOverride.Reference), "Asset not found in open archives.");
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RequiredZeroTakesPriorityOverNotLoadedInMultiSelection(bool reverse)
    {
        RunOnSta(() =>
        {
            using var form = new TestForm();
            using var grid = new AssetReferencePropertyGrid { Dock = DockStyle.Fill, PropertySort = PropertySort.NoSort };
            form.Controls.Add(grid);
            object[] selected =
            [
                DynamicTypeDescriptor.Create(new RequiredReferenceProperties { Required = "not_loaded" }),
                DynamicTypeDescriptor.Create(new RequiredReferenceProperties()),
            ];
            grid.SelectedObjects = reverse ? selected.Reverse().ToArray() : selected;
            form.Show();
            Application.DoEvents();

            Assert.Equal(Color.Red.ToArgb(), ValueBackground(grid, nameof(RequiredReferenceProperties.Required)).ToArgb());
        });
    }

    [Fact]
    public void MultiSelectionHighlightsAReferenceMissingFromAnySelectedObject()
    {
        RunOnSta(() =>
        {
            using var archiveEditor = CreateArchiveEditor();
            Program.ArchiveEditors.Add(archiveEditor);
            var present = new AssetCNTR("present");
            archiveEditor.archive.AddNewAsset(present, archiveEditor.archive.AddLayer());
            using var form = new TestForm();
            using var grid = new AssetReferencePropertyGrid { Dock = DockStyle.Fill, PropertySort = PropertySort.NoSort };
            form.Controls.Add(grid);
            grid.SelectedObjects =
            [
                DynamicTypeDescriptor.Create(new ReferenceProperties { Reference = present.assetID, Ignored = present.assetID }),
                DynamicTypeDescriptor.Create(new ReferenceProperties { Reference = "missing" }),
            ];
            form.Show();
            Application.DoEvents();

            Assert.Equal(Color.Yellow.ToArgb(), ValueBackground(grid, nameof(ReferenceProperties.Reference)).ToArgb());
            Assert.NotEqual(Color.Yellow.ToArgb(), ValueBackground(grid, nameof(ReferenceProperties.Ignored)).ToArgb());
            AssertGridToolTip(grid, nameof(ReferenceProperties.Ignored), "");
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MultiSelectionHighlightsDifferingNestedAndArrayReferences(bool reverse)
    {
        RunOnSta(() =>
        {
            using var archiveEditor = CreateArchiveEditor();
            Program.ArchiveEditors.Add(archiveEditor);
            var present = new AssetCNTR("present");
            archiveEditor.archive.AddNewAsset(present, archiveEditor.archive.AddLayer());
            var first = new NestedProperties
            {
                Nested = new NestedReference { NestedAsset = present.assetID },
                References = [present.assetID, 0],
            };
            var second = new NestedProperties
            {
                References = ["missing_array_reference", 0],
            };
            using var form = new TestForm();
            using var grid = new AssetReferencePropertyGrid { Dock = DockStyle.Fill, PropertySort = PropertySort.NoSort };
            form.Controls.Add(grid);
            object[] selected = [DynamicTypeDescriptor.Create(first), DynamicTypeDescriptor.Create(second)];
            grid.SelectedObjects = reverse ? selected.Reverse().ToArray() : selected;
            form.Show();
            Application.DoEvents();
            GridItem root = grid.SelectedGridItem;
            while (root.Parent != null)
                root = root.Parent;
            root.GridItems.Cast<GridItem>().Single(item => item.Label == nameof(NestedProperties.Nested)).Expanded = true;
            root.GridItems.Cast<GridItem>().Single(item => item.Label == nameof(NestedProperties.References)).Expanded = true;
            Application.DoEvents();

            Assert.Equal(Color.Yellow.ToArgb(), ValueBackground(grid, nameof(NestedReference.NestedAsset)).ToArgb());
            Assert.Equal(Color.Yellow.ToArgb(), ValueBackground(grid, "[0]").ToArgb());
            Assert.NotEqual(Color.Yellow.ToArgb(), ValueBackground(grid, "[1]").ToArgb());
            AssertGridToolTip(grid, "[0]", "Asset not found in open archives.");

            second.References[0] = present.assetID;
            grid.Refresh();
            Assert.NotEqual(Color.Yellow.ToArgb(), ValueBackground(grid, "[0]").ToArgb());
            AssertGridToolTip(grid, "[0]", "", movePointer: false);
        });
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void LinkEditorColorsLoadedEditedAndRefreshedReferences(bool legacy, bool darkMode)
    {
        RunOnSta(() =>
        {
            HexUIntTypeConverter.Legacy = legacy;
            Program.IsDarkMode = darkMode;
            LinkListEditor.LinkType = LinkType.Normal;
            using var archiveEditor = CreateArchiveEditor();
            Program.ArchiveEditors.Add(archiveEditor);
            var present = new AssetCNTR("present");
            var missing = new AssetCNTR("saved_missing");
            int layer = archiveEditor.archive.AddLayer();
            archiveEditor.archive.AddNewAsset(present, layer);
            Program.NameRepository.Add(present.assetID, present.assetName);
            Program.NameRepository.Add(missing.assetID, missing.assetName);
            var link = new Link(Game.BFBB)
            {
                TargetAsset = missing.assetID,
                ArgumentAsset = present.assetID,
                SourceCheckAsset = missing.assetID,
                Parameter1 = missing.assetID,
            };
            var constructor = typeof(LinkEditor).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                [typeof(Game), typeof(Link[]), typeof(LinkType), typeof(uint)], null);
            using var editor = (LinkEditor)constructor.Invoke([Game.BFBB, new[] { link }, LinkType.Normal, present.assetID]);
            var links = (ListBox)editor.Controls.Find("listBoxLinks", true).Single();
            var target = (TextBox)editor.Controls.Find("textBoxTargetAsset", true).Single();
            var argument = (TextBox)editor.Controls.Find("textBoxArgumentAsset", true).Single();
            var source = (TextBox)editor.Controls.Find("textBoxSourceCheckOrFlags", true).Single();
            var parameter = (TextBox)editor.Controls.Find("textBox1", true).Single();
            var assetMode = (CheckBox)editor.Controls.Find("checkBoxHex", true).Single();
            var toolTip = (ToolTip)typeof(LinkEditor).GetField("toolTip1",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(editor);
            string originalTargetToolTip = toolTip.GetToolTip(target);
            string originalParameterToolTip = toolTip.GetToolTip(parameter);
            Color normal = target.BackColor;
            links.SelectedIndex = 0;

            Color expected = darkMode ? Color.FromArgb(110, 95, 0) : Color.Yellow;
            Assert.Equal(expected, target.BackColor);
            Assert.Equal(darkMode ? Color.White : Color.Black, target.ForeColor);
            Assert.Equal(originalTargetToolTip + "\nAsset not found in open archives.", toolTip.GetToolTip(target));
            Assert.Equal(normal, argument.BackColor);
            Assert.Equal(expected, source.BackColor);
            assetMode.Checked = true;
            Assert.Equal(expected, parameter.BackColor);
            Assert.Equal(originalParameterToolTip + "\nAsset not found in open archives.", toolTip.GetToolTip(parameter));
            assetMode.Checked = false;
            Assert.Equal(normal, parameter.BackColor);
            Assert.Equal(originalParameterToolTip, toolTip.GetToolTip(parameter));
            target.Text = HexUIntTypeConverter.StringFromAssetID(present.assetID);
            Assert.Equal(normal, target.BackColor);
            Assert.Equal(originalTargetToolTip, toolTip.GetToolTip(target));
            target.Text = HexUIntTypeConverter.StringFromAssetID(missing.assetID);
            Assert.Equal(expected, target.BackColor);
            target.Text = "0xINVALID";
            Assert.Equal(Color.Red, target.BackColor);
            Assert.Equal(originalTargetToolTip, toolTip.GetToolTip(target));
        });
    }

    [Theory]
    [InlineData(LinkType.Normal, DialogResult.Cancel)]
    [InlineData(LinkType.Normal, DialogResult.None)]
    [InlineData(LinkType.Normal, DialogResult.OK)]
    [InlineData(LinkType.Timed, DialogResult.Cancel)]
    [InlineData(LinkType.Timed, DialogResult.None)]
    [InlineData(LinkType.Timed, DialogResult.OK)]
    [InlineData(LinkType.Progress, DialogResult.Cancel)]
    [InlineData(LinkType.Progress, DialogResult.None)]
    [InlineData(LinkType.Progress, DialogResult.OK)]
    [InlineData(LinkType.TimedRotu, DialogResult.Cancel)]
    [InlineData(LinkType.TimedRotu, DialogResult.None)]
    [InlineData(LinkType.TimedRotu, DialogResult.OK)]
    public void LinkEditorOnlyReturnsEditsOnConfirmation(LinkType linkType, DialogResult result)
    {
        RunOnSta(() =>
        {
            LinkListEditor.LinkType = linkType;
            var original = new Link(Game.BFBB)
            {
                TargetAsset = "original_target",
                ArgumentAsset = "original_argument",
                SourceCheckAsset = "original_source",
                EventReceiveID = 1,
                EventSendID = 2,
                Parameter1 = 0x7FC01234,
                Parameter2 = 2,
                Parameter3 = 3,
                Parameter4 = 4,
                Time = 7.5f,
                Flags = 17,
                Enabled = true,
            };
            Link[] originals = [original, new Link(Game.BFBB) { TargetAsset = "second_target" }];
            string before = JsonConvert.SerializeObject(originals);
            Exception failure = null;
            using var timer = new System.Windows.Forms.Timer { Interval = 10 };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                var editor = Application.OpenForms.OfType<LinkEditor>().Single();
                editor.Location = new Point(-20000, -20000);
                try
                {
                    var list = (ListBox)editor.Controls.Find("listBoxLinks", true).Single();
                    var working = (Link)list.Items[0];
                    Assert.NotSame(original, working);
                    Assert.Equal(before, JsonConvert.SerializeObject(list.Items.Cast<Link>().ToArray()));
                    list.SelectedIndex = 0;
                    var target = (TextBox)editor.Controls.Find("textBoxTargetAsset", true).Single();
                    target.Text = "edited_target";
                    var assetMode = (CheckBox)editor.Controls.Find("checkBoxHex", true).Single();
                    assetMode.Checked = true;
                    var parameter = (TextBox)editor.Controls.Find("textBox1", true).Single();
                    parameter.Text = "edited_parameter";
                    working.Time = 5;
                    working.Flags = 42;
                    working.Enabled = false;
                    Assert.Equal(before, JsonConvert.SerializeObject(originals));

                    list.ClearSelected();
                    list.SelectedIndex = 1;
                    ((Button)editor.Controls.Find("buttonRemove", true).Single()).PerformClick();
                    ((Button)editor.Controls.Find("buttonAdd", true).Single()).PerformClick();
                    if (result == DialogResult.None)
                        editor.Close();
                    else
                        ((Button)editor.Controls.Find(result == DialogResult.OK ? "buttonOK" : "buttonCancel", true).Single())
                            .PerformClick();
                }
                catch (Exception exception)
                {
                    failure = exception;
                    editor.Close();
                }
            };
            timer.Start();

            Link[] edited = LinkEditor.GetLinks(Game.BFBB, originals, linkType, 0);

            if (failure != null)
                ExceptionDispatchInfo.Capture(failure).Throw();
            Assert.Equal(before, JsonConvert.SerializeObject(originals));
            if (result != DialogResult.OK)
                Assert.Null(edited);
            else
            {
                Assert.Equal(2, edited.Length);
                var changed = Assert.Single(edited, link => link.TargetAsset == new AssetID("edited_target"));
                Assert.Equal(new AssetID("edited_parameter"), changed.Parameter1);
                Assert.Equal(5, changed.Time);
                Assert.Equal(42, changed.Flags);
                Assert.False(changed.Enabled);
                if (linkType is LinkType.Timed or LinkType.TimedRotu)
                    Assert.Equal(new[] { 0f, 5f }, edited.Select(link => link.Time).ToArray());
            }
        });
    }

    private static void AssertGridToolTip(AssetReferencePropertyGrid grid, string propertyName, string expected,
        bool movePointer = true)
    {
        var view = grid.Controls.Cast<Control>().Single(control => control.AccessibilityObject.Role == AccessibleRole.Table);
        var accessible = view.AccessibilityObject;
        var entry = Enumerable.Range(0, accessible.GetChildCount()).Select(accessible.GetChild)
            .Single(child => child.Name == propertyName);
        Rectangle bounds = view.RectangleToClient(entry.Bounds);
        if (movePointer)
            typeof(Control).GetMethod("OnMouseMove", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(view, [new MouseEventArgs(MouseButtons.None, 0, bounds.Right - 8, bounds.Top + bounds.Height / 2, 0)]);
        object window = typeof(AssetReferencePropertyGrid).GetField("gridWindow",
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(grid);
        var toolTip = (ToolTip)window.GetType().GetField("referenceToolTip",
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
        Assert.Equal(expected, toolTip.GetToolTip(view));
        if (grid.SelectedGridItem.Label == propertyName)
        {
            var edit = view.Controls.OfType<TextBox>().Single();
            Assert.Equal(expected, toolTip.GetToolTip(edit));
        }
    }

    private static Color ValueBackground(AssetReferencePropertyGrid grid, string propertyName)
    {
        var view = grid.Controls.Cast<Control>().Single(control => control.AccessibilityObject.Role == AccessibleRole.Table);
        var accessible = view.AccessibilityObject;
        var entry = Enumerable.Range(0, accessible.GetChildCount()).Select(accessible.GetChild)
            .Single(child => child.Name == propertyName);
        Rectangle row = grid.RectangleToClient(entry.Bounds);
        using var bitmap = new Bitmap(grid.Width, grid.Height);
        grid.DrawToBitmap(bitmap, grid.ClientRectangle);
        return bitmap.GetPixel(row.Right - 8, row.Top + row.Height / 2);
    }

    private static ArchiveEditor CreateArchiveEditor() => new(null, Platform.Unknown)
    {
        archive = new Archive(Platform.GameCube, Game.BFBB, DateTime.Now, "test", false, false, false),
    };

    private static void RunOnSta(Action action)
    {
        Exception failure = null;
        var thread = new Thread(() =>
        {
            var archiveManager = Program.ArchiveManager;
            var names = Program.NameRepository;
            bool legacy = HexUIntTypeConverter.Legacy;
            bool darkMode = Program.IsDarkMode;
            LinkType linkType = LinkListEditor.LinkType;
            try
            {
                Program.ArchiveManager = new ArchiveEditorManager();
                Program.NameRepository = new NameRepository();
                HexUIntTypeConverter.Legacy = false;
                Program.IsDarkMode = false;
                action();
            }
            catch (Exception exception) { failure = exception; }
            finally
            {
                Program.ArchiveManager = archiveManager;
                Program.NameRepository = names;
                HexUIntTypeConverter.Legacy = legacy;
                Program.IsDarkMode = darkMode;
                LinkListEditor.LinkType = linkType;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "Reference display test did not complete.");
        if (failure != null)
            ExceptionDispatchInfo.Capture(failure).Throw();
    }

    public sealed class ReferenceProperties
    {
        [IgnoreReferenceDisplay]
        public AssetID Ignored { get; set; } = "ignored_missing_reference";
        public AssetID Reference { get; set; }
        public AssetID Unknown { get; set; } = (AssetID)0x12345678;
        public AssetID Empty { get; set; }
        public int Number { get; set; } = 123;
    }

    public sealed class NestedProperties
    {
        public NestedReference Nested { get; set; } = new();
        public AssetID[] References { get; set; } = ["missing_array_reference"];
    }

    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class NestedReference
    {
        public AssetID NestedAsset { get; set; } = "missing_nested_reference";
        [ValidReferenceRequired]
        public AssetID RequiredNested { get; set; }
    }

    public class RequiredReferenceBase
    {
        [ValidReferenceRequired]
        public virtual AssetID Reference { get; set; }
        [ValidReferenceRequired]
        public AssetID InheritedRequired { get; set; }
    }

    public sealed class OptionalReferenceOverride : RequiredReferenceBase
    {
        public override AssetID Reference { get; set; }
    }

    public sealed class RequiredReferenceProperties
    {
        [ValidReferenceRequired]
        public AssetID Required { get; set; }
        public AssetID Optional { get; set; }
        [ValidReferenceRequired, IgnoreReferenceDisplay]
        public AssetID Ignored { get; set; }
    }

    private sealed class TestForm : Form
    {
        public TestForm()
        {
            ClientSize = new Size(480, 320);
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-20000, -20000);
            ShowInTaskbar = false;
        }

        protected override bool ShowWithoutActivation => true;
    }
}
