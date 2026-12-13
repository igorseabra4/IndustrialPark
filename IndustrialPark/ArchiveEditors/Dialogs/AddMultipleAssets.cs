using HipHopFile;
using IndustrialPark.Archives;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace IndustrialPark.ArchiveEditors
{
    public partial class AddMultipleAssets : Form
    {
        private readonly int normalClientHeight;

        public AddMultipleAssets()
        {
            InitializeComponent();

            comboBoxAssetTypes.Items.AddRange(Enum.GetValues(typeof(AssetType)).Cast<AssetType>().OrderBy(f => f.ToString()).Cast<object>().ToArray());

            buttonOK.Enabled = false;
            normalClientHeight = ClientSize.Height;
        }

        AssetType assetType = AssetType.Null;
        AHDRFlags AHDRflags = 0;
        List<string> assetNames = new List<string>();
        List<byte[]> assetData = new List<byte[]>();

        private void buttonImportRawData_Click(object sender, EventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog() { Multiselect = true };

            if (openFileDialog.ShowDialog() == DialogResult.OK)
            {
                foreach (string s in openFileDialog.FileNames)
                {
                    // If importing 'Animation' type files keep the extension ".anm"
                    if (assetType == AssetType.Animation)
                    {
                        assetNames.Add(Path.GetFileName(s));
                    }
                    else
                    {
                        assetNames.Add(Path.GetFileNameWithoutExtension(s));
                    }
                    
                    assetData.Add(File.ReadAllBytes(s));
                }
                buttonOK.Enabled = true;
                UpdateListBox();
            }
        }

        private void UpdateListBox()
        {
            listBox1.Items.Clear();

            foreach (string s in assetNames)
                // If importing 'Animation' type files keep the extension ".anm"
                if (assetType == AssetType.Animation)
                {
                    listBox1.Items.Add(Path.GetFileName(s));
                }
                else
                {
                    listBox1.Items.Add(Path.GetFileNameWithoutExtension(s));
                }
        }

        private void comboBoxAssetTypes_SelectedIndexChanged(object sender, EventArgs e)
        {
            assetType = (AssetType)comboBoxAssetTypes.SelectedItem;
            AHDRflags = AssetService.AHDRFlagsFromAssetType(assetType);

            bool isCustom = assetType == AssetType.Custom;
            customTypeGroup.Visible = isCustom;
            ClientSize = new System.Drawing.Size(ClientSize.Width, normalClientHeight + (isCustom ? customTypeGroup.Height + 7 : 0));
            label1.Visible = AHDRflags == 0;
        }

        private void listBox1_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete && listBox1.SelectedIndex >= 0 && listBox1.SelectedIndex < listBox1.Items.Count)
            {
                assetNames.RemoveAt(listBox1.SelectedIndex);
                assetData.RemoveAt(listBox1.SelectedIndex);

                UpdateListBox();
            }
        }

        private void buttonOK_Click(object sender, EventArgs e)
        {
            if (assetType == AssetType.Custom && !AssetHeader.IsValidCustomTypeCode(customTypeText.Text))
            {
                MessageBox.Show("Enter a custom asset type code of 1 to 4 single byte characters.", "Invalid custom type", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                DialogResult = DialogResult.None;
                return;
            }
            Close();
        }

        private List<Section_AHDR> BuildHeaders(Game game, Platform platform)
        {
            List<Section_AHDR> headers = new List<Section_AHDR>();
            for (int i = 0; i < assetNames.Count; i++)
            {
                Section_ADBG ADBG = new Section_ADBG(0, assetNames[i], "", 0);
                headers.Add(new Section_AHDR(Functions.BKDRHash(assetNames[i]), assetType, AHDRflags, ADBG, assetData[i], game, platform)
                {
                    fileSize = assetData[i].Length,
                    customAssetTypeCode = assetType == AssetType.Custom ? customTypeText.Text : null
                });
            }
            return headers;
        }

        public static (List<Section_AHDR> AHDRs, bool overwrite) GetAssets(Game game, Platform platform)
        {
            AddMultipleAssets a = new AddMultipleAssets();
            DialogResult d = a.ShowDialog();
            if (d == DialogResult.OK)
            {
                return (a.BuildHeaders(game, platform), a.checkBoxOverwrite.Checked);
            }
            return (null, false);
        }
    }
}
