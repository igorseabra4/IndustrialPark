using System.ComponentModel;
using System.Linq;

namespace IndustrialPark.SaveFile;

public class Section_LEDR : Block
{
    [Browsable(false)]
    public SaveFileGame Game { get; set; } = SaveFileGame.BFBB;

    [Description("Text displayed on file select menu.")]
    public string LevelLabel { get; set; }
    [Description("Percentage of game complete. Can be any number.")]
    public int GameProgress { get; set; }
    [Description("Unknown function.")]
    public int Unknown1 { get; set; }
    [Description("Unknown function.")]
    public int Unknown2 { get; set; }
    [Description("Unknown function.")]
    public int Unknown3 { get; set; }
    [Description("Image displayed as thumbnail of save file. Always set to None in Scooby.")]
    public ThumbIcon ThumbnailIcon { get; set; }
    [Description("Unknown function.")]
    public int Unknown4 { get; set; }
    [Description("Unknown function.")]
    public string UnknownText { get; set; }

    private Section_LEDR()
    {
        sectionIdentifier = SaveFileSection.LEDR;
        LevelLabel = "None";
        UnknownText = "--TakeMeToYourLeader--";
    }

    public Section_LEDR(SaveFileGame game)
    {
        Game = game;
        if (game == SaveFileGame.Scooby)
            ThumbnailIcon = ThumbIcon.None;
        sectionIdentifier = SaveFileSection.LEDR;
        LevelLabel = "None";
        UnknownText = "--TakeMeToYourLeader--";
    }

    public Section_LEDR(EndianBinaryReader binaryReader, SaveFileGame game)
    {
        sectionIdentifier = SaveFileSection.LEDR;
        Game = game;
        long sectionStart = ReadHeader(binaryReader, game == SaveFileGame.Scooby ? 80 : 88);
        byte[] label = binaryReader.ReadBytes(64);
        int terminator = System.Array.IndexOf(label, (byte)0);
        LevelLabel = new string(System.Array.ConvertAll(label.Take(terminator < 0 ? label.Length : terminator).ToArray(), b => (char)b));

        GameProgress = binaryReader.ReadInt32();
        Unknown1 = binaryReader.ReadInt32();
        Unknown2 = binaryReader.ReadInt32();
        Unknown3 = binaryReader.ReadInt32();
        if (game == SaveFileGame.Scooby)
            ThumbnailIcon = ThumbIcon.None;
        else
        {
            byte icon = binaryReader.ReadByte();
            ThumbnailIcon = icon == byte.MaxValue ? ThumbIcon.None : (ThumbIcon)icon;
            binaryReader.BaseStream.Position += 3;
            Unknown4 = binaryReader.ReadInt32();
        }

        int textSize = bytesUsed - (game == SaveFileGame.Scooby ? 80 : 88);
        UnknownText = new string(System.Array.ConvertAll(binaryReader.ReadBytes(textSize), b => (char)b));

        binaryReader.BaseStream.Position = blockSize + sectionStart;
    }
    
    public override void WriteData(EndianBinaryWriter writer)
    {
        sectionIdentifier = SaveFileSection.LEDR;
        long start = writer.BaseStream.Position;

        if (LevelLabel.Length > 64)
            LevelLabel = new string(LevelLabel.Take(64).ToArray());
        writer.WritePaddedString(LevelLabel, 64);
        writer.Write(GameProgress);
        writer.Write(Unknown1);
        writer.Write(Unknown2);
        writer.Write(Unknown3);

        if (Game != SaveFileGame.Scooby)
        {
            writer.Write(unchecked((byte)ThumbnailIcon));
            writer.Write(new byte[3]);
            writer.Write(Unknown4);
        }

        int maximumText = 0x100 - (Game == SaveFileGame.Scooby ? 80 : 88);
        if (UnknownText.Length > maximumText)
            UnknownText = new string(UnknownText.Take(maximumText).ToArray());
        foreach (char c in UnknownText)
            writer.Write((byte)c);
        bytesUsed = checked((int)(writer.BaseStream.Position - start));
        for (int i = bytesUsed; i < 0x100; i++)
            writer.Write((byte)0xBF);
        blockSize = checked((int)(writer.BaseStream.Position - start));
    }
}
