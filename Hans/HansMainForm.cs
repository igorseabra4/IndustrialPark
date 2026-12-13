using HipHopFile;
using Newtonsoft.Json;
using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace IndustrialPark.SaveFile;

public partial class HansMainForm : OwnerFocusForm
{
    public HansMainForm()
    {
        InitializeComponent();
        saveFileManager = new SaveFileManager();
        var folderItem = new ToolStripMenuItem("Game Files Folder...");
        folderItem.Click += gameFilesFolder_Click;
        gameToolStripMenuItem.DropDownItems.Add(new ToolStripSeparator());
        gameToolStripMenuItem.DropDownItems.Add(folderItem);
        UpdatePathStatus();
    }

    private void statusStripPaths_LayoutCompleted(object sender, EventArgs e) => UpdatePathStatus();

    private void UpdatePathStatus()
    {
        if (statusSavePath == null || statusGameFolder == null)
            return;
        StatusPathText.Set(statusSavePath, "Save: ", currentFile, "(not selected)");
        StatusPathText.Set(statusGameFolder, "Game folder: ", gameFolder, "(not selected)");
    }

    private SaveFileManager saveFileManager;
    private string currentFile;
    private SaveFileGame loadedGame;
    private Platform loadedPlatform;
    private string gameFolder;

    private void openToolStripMenuItem_Click(object sender, EventArgs e)
    {
        OpenFileDialog openFile = new OpenFileDialog();
        if (openFile.ShowDialog() == DialogResult.OK)
        {
            try
            {
                var manager = new SaveFileManager();
                manager.ReadFile(openFile.FileName, currentGame, currentPlatform);
                saveFileManager = manager;
                currentFile = openFile.FileName;
                UpdatePathStatus();
                loadedGame = currentGame;
                loadedPlatform = currentPlatform;
                saveToolStripMenuItem.Enabled = true;
                saveAsToolStripMenuItem.Enabled = true;
                groupBox1.Enabled = true;
                FillBlocksListBox();
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                MessageBox.Show("Unable to open save file. Check the selected game and platform settings. " + ex.Message);
            }
        }
    }

    private void saveToolStripMenuItem_Click(object sender, EventArgs e) => SaveTo(currentFile);

    private bool SaveTo(string path)
    {
        try
        {
            if (currentGame != loadedGame)
                throw new InvalidDataException("Select the loaded save's game before saving. Platform conversion is supported; game conversion is not.");
            if (saveFileManager.Blocks.OfType<Section_Scene>().Any(scene =>
                scene.SavePlatform.Endianness() != currentPlatform.Endianness() &&
                new BitReader(scene.Data, scene.SavePlatform.Endianness()).ReadBit()) && !EnsureGameFolder())
                return false;
            saveFileManager.WriteFile(path, currentGame, currentPlatform, out string comment, gameFolder);
            currentFile = path;
            UpdatePathStatus();
            propertyGridSectionEditor.Refresh();
            if (!string.IsNullOrEmpty(comment))
                MessageBox.Show(comment);
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is ArgumentException)
        {
            MessageBox.Show("Unable to save file: " + ex.Message);
            return false;
        }
    }

    private void saveAsToolStripMenuItem_Click(object sender, EventArgs e)
    {
        SaveFileDialog saveFile = new SaveFileDialog();
        if (saveFile.ShowDialog() == DialogResult.OK)
        {
            SaveTo(saveFile.FileName);
        }
    }

    private void FillBlocksListBox()
    {
        listBoxBlocks.Items.Clear();
        foreach (Block b in saveFileManager.Blocks)
            if (b is Section_Scene scene)
                listBoxBlocks.Items.Add(scene.SceneID);
            else
                listBoxBlocks.Items.Add(b.sectionIdentifier.ToString());
    }
    
    private void listBoxBlocks_SelectedIndexChanged(object sender, EventArgs e)
    {
        propertyGridSectionEditor.SelectedObject = null;
        if (listBoxBlocks.SelectedIndex < 0 || saveFileManager.Blocks == null || listBoxBlocks.SelectedIndex >= saveFileManager.Blocks.Count)
            return;
        var block = saveFileManager.Blocks[listBoxBlocks.SelectedIndex];
        if (loadedGame == SaveFileGame.BFBB && (loadedPlatform == Platform.GameCube || loadedPlatform == Platform.PS2))
        {
            if (block is Section_PLYR player)
                player.LoadFields();
            else if (block is Section_CNTR counters)
                counters.LoadFields();
        }
        if (block is Section_Scene scene)
        {
            scene.ClearInstances();
            if (loadedGame == SaveFileGame.BFBB && (loadedPlatform == Platform.GameCube || loadedPlatform == Platform.PS2) && EnsureGameFolder())
            {
                try
                {
                    scene.LoadInstances(gameFolder);
                }
                catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is ArgumentException)
                {
                    MessageBox.Show("Unable to load scene instances: " + ex.Message);
                }
            }
        }
        propertyGridSectionEditor.SelectedObject = block;
    }

    private void buttonAdd_Click(object sender, EventArgs e)
    {
        AddSectionDialog addSectionDialog = new AddSectionDialog();
        addSectionDialog.ShowDialog(this);
        if (addSectionDialog.OKed)
        {
            saveFileManager.AddNew(addSectionDialog.section, currentGame);

            Block b = saveFileManager.Blocks.Last();
            b.SavePlatform = currentPlatform;
            if (b is Section_Scene scene)
                listBoxBlocks.Items.Add(scene.SceneID);
            else
                listBoxBlocks.Items.Add(b.sectionIdentifier.ToString());
        }
    }

    private void buttonRemove_Click(object sender, EventArgs e)
    {
        if (listBoxBlocks.SelectedIndex > -1)
        {
            int removeIndex = listBoxBlocks.SelectedIndex;
            listBoxBlocks.SelectedIndex = -1;
            saveFileManager.Blocks.RemoveAt(removeIndex);
            listBoxBlocks.Items.RemoveAt(removeIndex);
        }
    }

    private void buttonCopy_Click(object sender, EventArgs e)
    {
        if (listBoxBlocks.SelectedIndex > -1)
        {
            Clipboard.SetText(JsonConvert.SerializeObject(
            (
                saveFileManager.Blocks[listBoxBlocks.SelectedIndex].sectionIdentifier,
                JsonConvert.SerializeObject(saveFileManager.Blocks[listBoxBlocks.SelectedIndex], Formatting.Indented)
            ), Formatting.Indented));
        }
    }

    private void buttonPaste_Click(object sender, EventArgs e)
    {
        try
        {
            (SaveFileSection, string) container = JsonConvert.DeserializeObject<(SaveFileSection, string)>(Clipboard.GetText());
            
            switch (container.Item1)
            {
                case SaveFileSection.CNTR:
                    saveFileManager.Blocks.Add(JsonConvert.DeserializeObject<Section_CNTR>(container.Item2));
                    break;
                case SaveFileSection.GDAT:
                    saveFileManager.Blocks.Add(JsonConvert.DeserializeObject<Section_GDAT>(container.Item2));
                    break;
                case SaveFileSection.LEDR:
                    saveFileManager.Blocks.Add(JsonConvert.DeserializeObject<Section_LEDR>(container.Item2));
                    break;
                case SaveFileSection.PLYR:
                    saveFileManager.Blocks.Add(JsonConvert.DeserializeObject<Section_PLYR>(container.Item2));
                    break;
                case SaveFileSection.PREF:
                    switch (currentGame)
                    {
                        case SaveFileGame.Scooby:
                            saveFileManager.Blocks.Add(JsonConvert.DeserializeObject<Section_PREF_Scooby>(container.Item2));
                            break;
                        case SaveFileGame.Movie:
                        case SaveFileGame.Incredibles:
                            saveFileManager.Blocks.Add(JsonConvert.DeserializeObject<Section_PREF_TSSM>(container.Item2));
                            break;
                        case SaveFileGame.BFBB:
                            saveFileManager.Blocks.Add(JsonConvert.DeserializeObject<Section_PREF_BFBB>(container.Item2));
                            break;
                    }
                    break;
                case SaveFileSection.ROOM:
                    saveFileManager.Blocks.Add(JsonConvert.DeserializeObject<Section_ROOM>(container.Item2));
                    break;
                case SaveFileSection.SFIL:
                    saveFileManager.Blocks.Add(JsonConvert.DeserializeObject<Section_SFIL>(container.Item2));
                    break;
                case SaveFileSection.SVID:
                    saveFileManager.Blocks.Add(JsonConvert.DeserializeObject<Section_SVID>(container.Item2));
                    break;
                case SaveFileSection.Scene:
                    saveFileManager.Blocks.Add(JsonConvert.DeserializeObject<Section_Scene>(container.Item2));
                    break;
                default:
                    throw new Exception("Unknown section type");
            }

            Block b = saveFileManager.Blocks.Last();
            if (b is Section_Scene scene)
                listBoxBlocks.Items.Add(scene.SceneID);
            else
                listBoxBlocks.Items.Add(b.sectionIdentifier.ToString());
        }
        catch (Exception ex)
        {
            MessageBox.Show("Error pasting section: " + ex.Message + "\nAre you sure you have a section copied?");
        }
    }

    private void buttonArrowUp_Click(object sender, EventArgs e)
    {
        if (listBoxBlocks.SelectedIndex > -1)
        {
            int previndex = listBoxBlocks.SelectedIndex;

            if (previndex > 0)
            {
                Block previous = saveFileManager.Blocks[previndex - 1];
                saveFileManager.Blocks[previndex - 1] = saveFileManager.Blocks[previndex];
                saveFileManager.Blocks[previndex] = previous;
            }

            FillBlocksListBox();
            listBoxBlocks.SelectedIndex = Math.Max(previndex - 1, 0);
        }
    }

    private void buttonArrowDown_Click(object sender, EventArgs e)
    {
        if (listBoxBlocks.SelectedIndex > -1)
        {
            int previndex = listBoxBlocks.SelectedIndex;

            if (previndex < listBoxBlocks.Items.Count - 1)
            {
                Block previous = saveFileManager.Blocks[previndex + 1];
                saveFileManager.Blocks[previndex + 1] = saveFileManager.Blocks[previndex];
                saveFileManager.Blocks[previndex] = previous;
            }

            FillBlocksListBox();
            listBoxBlocks.SelectedIndex = Math.Min(previndex + 1, listBoxBlocks.Items.Count - 1);
        }
    }

    private void propertyGridSectionEditor_PropertyValueChanged(object s, PropertyValueChangedEventArgs e)
    {
        if (propertyGridSectionEditor.SelectedObject is not Section_Scene scene)
            return;
        if (!string.Equals(listBoxBlocks.Items[listBoxBlocks.SelectedIndex] as string, scene.SceneID, StringComparison.Ordinal))
            listBoxBlocks.Items[listBoxBlocks.SelectedIndex] = scene.SceneID;
        else if (scene.Instances == null || !scene.Instances.IsCurrent)
            listBoxBlocks_SelectedIndexChanged(s, EventArgs.Empty);
    }

    private void aboutToolStripMenuItem_Click(object sender, EventArgs e)
    {
        MessageBox.Show("Hans is a save file editor for Heavy Iron Studios games by igorseabra4; additional credits go to Seil for figuring out the format in the first place!");
    }

    private void closeToolStripMenuItem_Click(object sender, EventArgs e)
    {
        Close();
    }

    private SaveFileGame currentGame = SaveFileGame.BFBB;
    private Platform currentPlatform = Platform.GameCube;

    private void scoobyDooToolStripMenuItem_Click(object sender, EventArgs e)
    {
        currentGame = SaveFileGame.Scooby;
        scoobyDooToolStripMenuItem.Checked = true;
        battleForBikiniBottomToolStripMenuItem.Checked = false;
        movieGameToolStripMenuItem.Checked = false;
        theIncrediblesToolStripMenuItem.Checked = false;
    }

    private void battleForBikiniBottomToolStripMenuItem_Click(object sender, EventArgs e)
    {
        currentGame = SaveFileGame.BFBB;
        scoobyDooToolStripMenuItem.Checked = false;
        battleForBikiniBottomToolStripMenuItem.Checked = true;
        movieGameToolStripMenuItem.Checked = false;
        theIncrediblesToolStripMenuItem.Checked = false;
    }

    private void movieGameToolStripMenuItem_Click(object sender, EventArgs e)
    {
        currentGame = SaveFileGame.Movie;
        scoobyDooToolStripMenuItem.Checked = false;
        battleForBikiniBottomToolStripMenuItem.Checked = false;
        movieGameToolStripMenuItem.Checked = true;
        theIncrediblesToolStripMenuItem.Checked = false;
    }

    private void theIncrediblesToolStripMenuItem_Click(object sender, EventArgs e)
    {
        currentGame = SaveFileGame.Incredibles;
        scoobyDooToolStripMenuItem.Checked = false;
        battleForBikiniBottomToolStripMenuItem.Checked = false;
        movieGameToolStripMenuItem.Checked = false;
        theIncrediblesToolStripMenuItem.Checked = true;
    }

    private void gameCubeToolStripMenuItem_Click(object sender, EventArgs e)
    {
        currentPlatform = Platform.GameCube;
        gameCubeToolStripMenuItem.Checked = true;
        playstation2ToolStripMenuItem.Checked = false;
        xboxToolStripMenuItem.Checked = false;
    }

    private void playstation2ToolStripMenuItem_Click(object sender, EventArgs e)
    {
        currentPlatform = Platform.PS2;
        gameCubeToolStripMenuItem.Checked = false;
        playstation2ToolStripMenuItem.Checked = true;
        xboxToolStripMenuItem.Checked = false;
    }

    private void xboxToolStripMenuItem_Click(object sender, EventArgs e)
    {
        currentPlatform = Platform.Xbox;
        gameCubeToolStripMenuItem.Checked = false;
        playstation2ToolStripMenuItem.Checked = false;
        xboxToolStripMenuItem.Checked = true;
    }

    private void gameFilesFolder_Click(object sender, EventArgs e)
    {
        if (ChooseGameFolder())
            listBoxBlocks_SelectedIndexChanged(sender, e);
    }

    private bool ChooseGameFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Select the extracted BFBB game files folder (containing boot.HIP and matching asset layouts).",
            SelectedPath = gameFolder ?? ""
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return false;
        try
        {
            gameFolder = SaveFileScene.ValidateGameFolder(dialog.SelectedPath);
            UpdatePathStatus();
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
        {
            MessageBox.Show("Invalid game files folder: " + ex.Message);
            return false;
        }
    }

    private bool EnsureGameFolder()
    {
        if (gameFolder != null)
        {
            try
            {
                gameFolder = SaveFileScene.ValidateGameFolder(gameFolder);
                UpdatePathStatus();
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                MessageBox.Show("The selected game files folder is no longer available: " + ex.Message);
                gameFolder = null;
                UpdatePathStatus();
            }
        }
        MessageBox.Show("Select a complete extracted BFBB game files folder before using scene functions.");
        return ChooseGameFolder();
    }

    private void reportToolStripMenuItem_Click(object sender, EventArgs e)
    {
        if (saveFileManager.Blocks == null || listBoxBlocks.SelectedIndex < 0 || listBoxBlocks.SelectedIndex >= saveFileManager.Blocks.Count)
        {
            MessageBox.Show("Please open a save and select a scene block to generate a report.");
            return;
        }
        if (loadedGame != SaveFileGame.BFBB || (loadedPlatform != Platform.GameCube && loadedPlatform != Platform.PS2))
        {
            MessageBox.Show("Room bit reports support BFBB GameCube and PS2 saves. Select the correct settings before opening the save.");
            return;
        }
        if (saveFileManager.Blocks[listBoxBlocks.SelectedIndex] is not Section_Scene scene)
        {
            MessageBox.Show("Select a four-character scene block (for example HB01). ROOM stores the current scene ID, not its persistent bits.");
            return;
        }
        if (!EnsureGameFolder())
            return;
        try
        {
            var state = SaveFileScene.Read(scene, gameFolder);
            new ScrollableMessageBox(scene.SceneID + " Report", SaveFileScene.GenerateReport(state)).Show(this);
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is ArgumentException)
        {
            MessageBox.Show("Unable to generate scene report: " + ex.Message);
        }
    }
}
