using HipHopFile;
using IndustrialPark;
using IndustrialPark.ArchiveEditors;
using IndustrialPark.Archives;
using IndustrialPark.Assets;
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

    [Fact]
    public void PropertyGridPaintsMissingValuesAndRestoresThemWhenReferencesBecomeAvailable()
    {
        RunOnSta(() =>
        {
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

            Assert.Equal(Color.Red.ToArgb(), ValueBackground(grid, nameof(ReferenceProperties.Reference)).ToArgb());
            Assert.Equal(Color.Red.ToArgb(), ValueBackground(grid, nameof(ReferenceProperties.Unknown)).ToArgb());
            Assert.NotEqual(Color.Red.ToArgb(), ValueBackground(grid, nameof(ReferenceProperties.Empty)).ToArgb());
            Assert.NotEqual(Color.Red.ToArgb(), ValueBackground(grid, nameof(ReferenceProperties.Number)).ToArgb());

            archiveEditor.archive.AddNewAsset(missing, archiveEditor.archive.AddLayer());
            Program.ArchiveManager.NotifyAssetReferencesChanged();
            Application.DoEvents();
            Assert.NotEqual(Color.Red.ToArgb(), ValueBackground(grid, nameof(ReferenceProperties.Reference)).ToArgb());

            Program.ArchiveEditors.Remove(archiveEditor);
            Program.ArchiveManager.NotifyAssetReferencesChanged();
            Application.DoEvents();
            Assert.Equal(Color.Red.ToArgb(), ValueBackground(grid, nameof(ReferenceProperties.Reference)).ToArgb());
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

            Assert.Equal(Color.Red.ToArgb(), ValueBackground(grid, nameof(NestedReference.NestedAsset)).ToArgb());
            Assert.Equal(Color.Red.ToArgb(), ValueBackground(grid, "[0]").ToArgb());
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
                DynamicTypeDescriptor.Create(new ReferenceProperties { Reference = present.assetID }),
                DynamicTypeDescriptor.Create(new ReferenceProperties { Reference = "missing" }),
            ];
            form.Show();
            Application.DoEvents();

            Assert.Equal(Color.Red.ToArgb(), ValueBackground(grid, nameof(ReferenceProperties.Reference)).ToArgb());
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LinkEditorColorsLoadedEditedAndRefreshedReferences(bool legacy)
    {
        RunOnSta(() =>
        {
            HexUIntTypeConverter.Legacy = legacy;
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
            Color normal = target.BackColor;
            links.SelectedIndex = 0;

            Assert.Equal(Color.Red, target.BackColor);
            Assert.Equal(normal, argument.BackColor);
            Assert.Equal(Color.Red, source.BackColor);
            assetMode.Checked = true;
            Assert.Equal(Color.Red, parameter.BackColor);
            assetMode.Checked = false;
            Assert.Equal(normal, parameter.BackColor);
            target.Text = HexUIntTypeConverter.StringFromAssetID(present.assetID);
            Assert.Equal(normal, target.BackColor);
            target.Text = HexUIntTypeConverter.StringFromAssetID(missing.assetID);
            Assert.Equal(Color.Red, target.BackColor);

            _ = editor.Handle;
            archiveEditor.archive.AddNewAsset(missing, layer);
            Program.ArchiveManager.NotifyAssetReferencesChanged();
            Application.DoEvents();
            Assert.Equal(normal, target.BackColor);
            Assert.Equal(normal, source.BackColor);
        });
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
            LinkType linkType = LinkListEditor.LinkType;
            try
            {
                Program.ArchiveManager = new ArchiveEditorManager();
                Program.NameRepository = new NameRepository();
                HexUIntTypeConverter.Legacy = false;
                action();
            }
            catch (Exception exception) { failure = exception; }
            finally
            {
                Program.ArchiveManager = archiveManager;
                Program.NameRepository = names;
                HexUIntTypeConverter.Legacy = legacy;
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
