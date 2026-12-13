using HipHopFile;
using IndustrialPark.Archives;
using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace IndustrialPark.ArchiveEditors
{
    public partial class AssetHeader : Form
    {
        private bool programIsChangingStuff = false;
        System.Drawing.Color defaultColor;
        private int normalClientHeight;
        private string originalCustomCode;

        public AssetHeader()
        {
            InitializeComponent();

            foreach (AssetType o in Enum.GetValues(typeof(AssetType)).Cast<AssetType>().OrderBy(f => f.ToString()))
                comboBoxAssetTypes.Items.Add(new AssetTypeContainer(o));

            buttonOK.Enabled = false;
            defaultColor = textBoxAssetID.BackColor;
            InitializeCustomTypeEditor(null);
        }

        public AssetHeader(Section_AHDR AHDR)
        {
            InitializeComponent();

            programIsChangingStuff = true;

            if (AHDR.assetType == AssetType.Texture || AHDR.assetType == AssetType.TextureStream)
            {
                comboBoxAssetTypes.Items.Add(new AssetTypeContainer(AssetType.Texture));
                comboBoxAssetTypes.Items.Add(new AssetTypeContainer(AssetType.TextureStream));

                comboBoxAssetTypes.SelectedIndex = AHDR.assetType == AssetType.Texture ? 0 : 1;
            }
            //else if (AHDR.assetType == AssetType.Sound || AHDR.assetType == AssetType.SoundStream)
            //{
            //    comboBoxAssetTypes.Items.Add(new AssetTypeContainer(AssetType.Sound));
            //    comboBoxAssetTypes.Items.Add(new AssetTypeContainer(AssetType.SoundStream));
            //}
            else if (AHDR.assetType == AssetType.SimpleObject || AHDR.assetType == AssetType.Track)
            {
                comboBoxAssetTypes.Items.Add(new AssetTypeContainer(AssetType.SimpleObject));
                comboBoxAssetTypes.Items.Add(new AssetTypeContainer(AssetType.Track));

                comboBoxAssetTypes.SelectedIndex = AHDR.assetType == AssetType.SimpleObject ? 0 : 1;
            }
            else
            {
                comboBoxAssetTypes.Items.Add(new AssetTypeContainer(AHDR.assetType));
                comboBoxAssetTypes.SelectedIndex = 0;
            }

            defaultColor = textBoxAssetID.BackColor;

            textBoxAssetID.Text = "0x" + AHDR.assetID.ToString("X8");
            checkSourceFile.Checked = (AHDR.flags & AHDRFlags.SOURCE_FILE) != 0;
            checkSourceVirtual.Checked = (AHDR.flags & AHDRFlags.SOURCE_VIRTUAL) != 0;
            checkReadT.Checked = (AHDR.flags & AHDRFlags.READ_TRANSFORM) != 0;
            checkWriteT.Checked = (AHDR.flags & AHDRFlags.WRITE_TRANSFORM) != 0;

            assetID = AHDR.assetID;
            assetType = AHDR.assetType;
            assetName = AHDR.ADBG.assetName;
            assetFileName = AHDR.ADBG.assetFileName;
            checksum = AHDR.ADBG.checksum;
            data = AHDR.data;

            textBoxAssetName.Text = AHDR.ADBG.assetName;
            textBoxAssetFileName.Text = AHDR.ADBG.assetFileName;
            labelRawDataSize.Text = "Raw Data Size: " + AHDR.data.Length.ToString();
            textBoxChecksum.Text = "0x" + AHDR.ADBG.checksum.ToString("X8");

            programIsChangingStuff = false;
            InitializeCustomTypeEditor(AHDR.customAssetTypeCode);
        }

        public static Section_AHDR GetAsset(Game game, Platform platform, Section_AHDR existing = null)
        {
            var a = existing == null ? new AssetHeader() : new AssetHeader(existing);
            if (a.ShowDialog() == DialogResult.OK)
            {
                AHDRFlags flags =
                    (a.checkSourceFile.Checked ? AHDRFlags.SOURCE_FILE : 0) |
                    (a.checkSourceVirtual.Checked ? AHDRFlags.SOURCE_VIRTUAL : 0) |
                    (a.checkReadT.Checked ? AHDRFlags.READ_TRANSFORM : 0) |
                    (a.checkWriteT.Checked ? AHDRFlags.WRITE_TRANSFORM : 0);

                Section_ADBG ADBG = new Section_ADBG(0, a.assetName, a.assetFileName, a.checksum);

                Section_AHDR AHDR = new Section_AHDR(a.assetID, a.assetType, flags, ADBG, a.data, game, platform)
                {
                    fileSize = a.data.Length,
                    plusValue = 0,
                    customAssetTypeCode = a.assetType == AssetType.Custom ? a.customTypeText.Text : null
                };

                return AHDR;
            }
            return null;
        }

        uint assetID = 0;
        AssetType assetType = 0;
        string assetName = "";
        string assetFileName = "";

        int checksum = 0;
        byte[] data = new byte[0];

        private void InitializeCustomTypeEditor(string customCode)
        {
            originalCustomCode = customCode;
            normalClientHeight = ClientSize.Height;
            customTypeText.Text = originalCustomCode ?? "";
            UpdateCustomTypeEditor();
        }

        private void UpdateCustomTypeEditor()
        {
            bool isCustom = assetType == AssetType.Custom;
            customTypeGroup.Visible = isCustom;
            ClientSize = new System.Drawing.Size(ClientSize.Width, normalClientHeight + (isCustom ? customTypeGroup.Height + 7 : 0));
        }

        private void comboBoxAssetTypes_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (programIsChangingStuff || comboBoxAssetTypes.Items.Count < 2)
                return;

            var container = (AssetTypeContainer)comboBoxAssetTypes.SelectedItem;
            assetType = container.assetType;
            UpdateCustomTypeEditor();

            AHDRFlags flags = AssetService.AHDRFlagsFromAssetType(assetType);

            checkSourceFile.Checked = (flags & AHDRFlags.SOURCE_FILE) != 0;
            checkSourceVirtual.Checked = (flags & AHDRFlags.SOURCE_VIRTUAL) != 0;
            checkReadT.Checked = (flags & AHDRFlags.READ_TRANSFORM) != 0;
            checkWriteT.Checked = (flags & AHDRFlags.WRITE_TRANSFORM) != 0;

            label1.Visible = flags == 0;
        }

        private void textBoxAssetID_TextChanged(object sender, EventArgs e)
        {
            if (programIsChangingStuff)
                return;

            try
            {
                textBoxAssetID.BackColor = defaultColor;
                assetID = Convert.ToUInt32(textBoxAssetID.Text, 16);
            }
            catch
            {
                textBoxAssetID.BackColor = System.Drawing.Color.Red;
                assetID = 0;
            }
        }

        private void buttonImportRawData_Click(object sender, EventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog();
            if (openFileDialog.ShowDialog() == DialogResult.OK)
            {
                data = File.ReadAllBytes(openFileDialog.FileName);
                textBoxAssetName.Text = Path.GetFileName(openFileDialog.FileName);
                labelRawDataSize.Text = "Raw Data Size: " + data.Length.ToString();
                buttonOK.Enabled = true;
            }
        }

        private void textBoxAssetName_TextChanged(object sender, EventArgs e)
        {
            if (programIsChangingStuff)
                return;

            if (textBoxAssetName.Text.Contains(";"))
                textBoxAssetName.Text = textBoxAssetName.Text.Replace(";", "_");
            else
            {
                assetName = textBoxAssetName.Text;
                textBoxAssetID.Text = "0x" + Functions.BKDRHash(assetName).ToString("X8");
            }
        }

        private void textBoxAssetFilename_TextChanged(object sender, EventArgs e)
        {
            if (programIsChangingStuff)
                return;

            assetFileName = textBoxAssetFileName.Text;
        }

        private void textBoxChecksum_TextChanged(object sender, EventArgs e)
        {
            if (programIsChangingStuff)
                return;

            try
            {
                textBoxChecksum.BackColor = defaultColor;
                checksum = Convert.ToInt32(textBoxChecksum.Text, 16);
            }
            catch
            {
                textBoxChecksum.BackColor = System.Drawing.Color.Red;
                checksum = 0;
            }
        }

        internal static bool IsValidCustomTypeCode(string code, string originalCode = null)
        {
            bool unchanged = code == originalCode && originalCode != null;
            bool known = Enum.GetValues<AssetType>().Where(t => t != AssetType.Custom)
                .Any(t => t.GetCode().Trim() == code.Trim());
            return code.Length >= 1 && code.Length <= 4 && !code.Any(c => c > byte.MaxValue) &&
                (unchanged || (!string.IsNullOrWhiteSpace(code) && !known && !code.Any(c => c < 32 || c > 126)));
        }

        private void buttonOK_Click(object sender, EventArgs e)
        {
            if (assetType == AssetType.Custom && !IsValidCustomTypeCode(customTypeText.Text, originalCustomCode))
            {
                MessageBox.Show("Enter an unrecognized asset type code of 1 to 4 printable single-byte characters.", "Invalid custom type", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                DialogResult = DialogResult.None;
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
