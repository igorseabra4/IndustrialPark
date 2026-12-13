using HipHopFile;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IndustrialPark.SaveFile;

public class SaveFileManager
{
    private byte[] gciData;
    private byte[] xboxPostData;
    public List<Block> Blocks { get; set; }
    public bool IsGciEmpty => gciData == null || gciData.Length == 0;

    public void ReadFile(string fileName, SaveFileGame game, Platform platform)
    {
        ReadFile(File.ReadAllBytes(fileName), game, platform);
    }

    public void ReadFile(byte[] file, SaveFileGame game, Platform platform)
    {
        using var reader = new EndianBinaryReader(file, platform.Endianness());
        ReadFile(reader, game, platform);
    }

    public int gciDataSize(SaveFileGame game)
    {
        switch (game)
        {
            case SaveFileGame.Movie: 
            case SaveFileGame.Scooby:
                return 0x4040;
            case SaveFileGame.BFBB: 
            case SaveFileGame.Incredibles:
                return 0x6040;
        }
        return 0;
    }

    public void ReadFile(EndianBinaryReader binaryReader, SaveFileGame game, Platform platform)
    {
        binaryReader.endianness = platform.Endianness();
        if (platform == Platform.GameCube)
        {
            switch (game)
            {
                case SaveFileGame.BFBB:
                case SaveFileGame.Incredibles:
                    gciData = binaryReader.ReadBytes(0x6040);
                    break;
                case SaveFileGame.Movie:
                case SaveFileGame.Scooby:
                    gciData = binaryReader.ReadBytes(0x4040);
                    break;
            }
        }
        else
            gciData = null;

        Blocks = new List<Block>();
        xboxPostData = null;
        long dataStart = binaryReader.BaseStream.Position;
        long dataEnd = binaryReader.BaseStream.Length;
        string currentSection;

        bool continueLoop = true;
        while (binaryReader.BaseStream.Position < dataEnd && continueLoop)
        {
            long start = binaryReader.BaseStream.Position;
            if (dataEnd - start < 4)
                throw new InvalidDataException("Truncated save section tag.");
            uint tag = binaryReader.ReadUInt32();
            currentSection = new string(new[] { (char)(tag >> 24), (char)((tag >> 16) & 0xFF), (char)((tag >> 8) & 0xFF), (char)(tag & 0xFF) });
            if (tag != 0)
            {
                if (dataEnd - start < 12)
                    throw new InvalidDataException("Truncated save section header.");
                int size = binaryReader.ReadInt32();
                int used = binaryReader.ReadInt32();
                binaryReader.BaseStream.Position = start + 4;
                if (currentSection == "GDAT")
                {
                    if (start != dataStart || size != 1 || used < 16 || used > dataEnd - dataStart)
                        throw new InvalidDataException("Invalid GDAT version, position, or recorded size.");
                    dataEnd = dataStart + used;
                }
                else if (size < 0 || used < 0 || used > size || size > dataEnd - start - 12)
                    throw new InvalidDataException($"Invalid {currentSection} section extent.");
            }

            switch (currentSection)
            {
                case "CNTR":
                    Blocks.Add(new Section_CNTR(binaryReader, game));
                    break;
                case "GDAT":
                    Blocks.Add(new Section_GDAT(binaryReader));
                    break;
                case "LEDR":
                    Blocks.Add(new Section_LEDR(binaryReader, game));
                    break;
                case "PLYR":
                    Blocks.Add(new Section_PLYR(binaryReader));
                    break;
                case "PREF":
                    switch (game)
                    {
                        case SaveFileGame.Scooby:
                            Blocks.Add(new Section_PREF_Scooby(binaryReader));
                            break;
                        case SaveFileGame.Movie:
                        case SaveFileGame.Incredibles:
                            Blocks.Add(new Section_PREF_TSSM(binaryReader));
                            break;
                        case SaveFileGame.BFBB:
                            Blocks.Add(new Section_PREF_BFBB(binaryReader));
                            break;
                    }
                    break;
                case "ROOM":
                    Blocks.Add(new Section_ROOM(binaryReader));
                    break;
                case "SFIL":
                    Blocks.Add(new Section_SFIL(binaryReader));
                    if (platform == Platform.Xbox)
                    {
                        xboxPostData = binaryReader.ReadBytes(20);
                        continueLoop = false;
                    }
                    break;
                case "SVID":
                    Blocks.Add(new Section_SVID(binaryReader));
                    break;
                default:
                    if (currentSection != "\0\0\0\0")
                        Blocks.Add(new Section_Scene(binaryReader, currentSection));
                    else
                        continueLoop = false;
                    break;
            }
        }

        foreach (var block in Blocks)
        {
            block.SavePlatform = platform;
            if (game == SaveFileGame.BFBB && (platform == Platform.GameCube || platform == Platform.PS2))
            {
                if (block is Section_PLYR player)
                    player.LoadFields();
                else if (block is Section_CNTR counters)
                    counters.LoadFields();
            }
        }
    }

    public void WriteFile(string fileName, SaveFileGame game, Platform platform, out string comment, string gameFolder = null)
    {
        comment = null;
        bool updateChecksum = game == SaveFileGame.BFBB && (platform == Platform.GameCube || platform == Platform.PS2);
        if (updateChecksum && (Blocks == null || Blocks.Count == 0 || Blocks[0] is not Section_GDAT || Blocks.OfType<Section_GDAT>().Count() != 1))
            throw new InvalidDataException("BFBB saves require exactly one GDAT header as the first block.");

        if (platform == Platform.GameCube && gciData == null)
            comment = "Note: you are saving a file in the GameCube format, but since you're converting from another platform, the GCI data of the file is not present. " +
                "You must add it yourself with a hex editor before the file is useable. " +
                "Use an existing GCI file and replace the data starting at 0x" + gciDataSize(game).ToString("X4") + " with this file.";

        using var dataWriter = new EndianBinaryWriter(platform.Endianness());
        long gdatUsedPos = -1;
        foreach (Block block in Blocks)
        {
            if (block is Section_GDAT)
                gdatUsedPos = dataWriter.BaseStream.Position + 8;
            Block output = block;
            bool convert = block.SavePlatform.Endianness() != platform.Endianness();
            if (convert && (block is Section_PLYR || block is Section_CNTR || block is Section_Scene))
            {
                if (game != SaveFileGame.BFBB)
                    throw new InvalidDataException("Bit-field endian conversion currently requires the BFBB layout.");
                if (block is Section_PLYR player)
                {
                    var fields = SaveFileFields.Player(() => player.Data, data => player.Data = data, block.SavePlatform.Endianness());
                    output = new Section_PLYR { Data = fields.ConvertTo(platform.Endianness()) };
                }
                else if (block is Section_CNTR counters)
                {
                    var fields = SaveFileFields.Counters(() => counters.Data, data => counters.Data = data, block.SavePlatform.Endianness());
                    output = new Section_CNTR(game) { Data = fields.ConvertTo(platform.Endianness()) };
                }
                else if (block is Section_Scene scene)
                    output = new Section_Scene { SceneID = scene.SceneID, Data = SaveFileScene.ConvertTo(scene, platform, gameFolder) };
            }
            output.Write(dataWriter);
        }
        if (gdatUsedPos < 0)
            throw new InvalidDataException("The save file requires a GDAT header.");
        int dataSize = checked((int)dataWriter.BaseStream.Length);
        dataWriter.BaseStream.Position = gdatUsedPos;
        dataWriter.Write(dataSize);
        uint checksum = 0;
        if (updateChecksum)
        {
            const int headerSize = 16;
            var serialized = (MemoryStream)dataWriter.BaseStream;
            checksum = Section_GDAT.CalculateChecksum(serialized.GetBuffer().AsSpan(headerSize, dataSize - headerSize));
            dataWriter.BaseStream.Position = headerSize - sizeof(uint);
            dataWriter.Write(checksum);
        }

        var writer = dataWriter;
        writer.BaseStream.Position = dataSize;

        if (platform == Platform.GameCube)
            for (int i = dataSize; i < 0xE000; i++)
                writer.Write((byte)0);
        else if (platform == Platform.Xbox)
        {
            if (xboxPostData != null)
                writer.Write(xboxPostData);
            else
                comment = "Note: you are saving a file in the Xbox format, but since you're converting from another platform, the footer (20 bytes at the end of the file) is not present. " +
                "You must add it yourself with a hex editor before the file is useable.";
        }

        string destination = Path.GetFullPath(fileName);
        string temporary = Path.Combine(Path.GetDirectoryName(destination), ".hans-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                if (platform == Platform.GameCube && gciData != null)
                    stream.Write(gciData);
                writer.BaseStream.Position = 0;
                writer.BaseStream.CopyTo(stream);
                stream.Flush(true);
            }
            if (File.Exists(destination))
                File.Replace(temporary, destination, null);
            else
                File.Move(temporary, destination);
            if (updateChecksum)
                ((Section_GDAT)Blocks[0]).Checksum = checksum;
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    public void AddNew(SaveFileSection section, SaveFileGame game)
    {
        switch (section)
        {
            case SaveFileSection.CNTR:
                Blocks.Add(new Section_CNTR(game));
                break;
            case SaveFileSection.GDAT:
                Blocks.Add(new Section_GDAT());
                break;
            case SaveFileSection.LEDR:
                Blocks.Add(new Section_LEDR(game));
                break;
            case SaveFileSection.PLYR:
                Blocks.Add(new Section_PLYR());
                break;
            case SaveFileSection.PREF:
                switch (game)
                {
                    case SaveFileGame.Scooby:
                        Blocks.Add(new Section_PREF_Scooby());
                        break;
                    case SaveFileGame.Movie:
                    case SaveFileGame.Incredibles:
                        Blocks.Add(new Section_PREF_TSSM());
                        break;
                    case SaveFileGame.BFBB:
                        Blocks.Add(new Section_PREF_BFBB());
                        break;
                }
                break;
            case SaveFileSection.ROOM:
                Blocks.Add(new Section_ROOM());
                break;
            case SaveFileSection.SFIL:
                Blocks.Add(new Section_SFIL());
                break;
            case SaveFileSection.SVID:
                Blocks.Add(new Section_SVID());
                break;
            case SaveFileSection.Scene:
                Blocks.Add(new Section_Scene());
                break;
            default:
                throw new Exception("Unknown section type");
        }
    }
}
