namespace NovelForgeEngine.AI.Tests.Tokenization;

public sealed class MarianTokenizerDecodePiecesTests
{
    [Fact]
    public void DecodePieces_MapsCompactIdsAndReplacesSentencePieceSpaces()
    {
        string?[] inverseVocab =
        [
            "<pad>",
            "<s>",
            "</s>",
            "<unk>",
            "\u2581Sơn",
            "\u2581môn",
            "\u2581đã",
            "\u2581mở",
            ".",
        ];
        HashSet<int> special = [0, 1, 2, 3];

        var result = MarianTokenizer.DecodePieces([1, 4, 5, 6, 7, 8, 2], inverseVocab, special);

        Assert.Equal("Sơn môn đã mở.", result);
    }

    [Fact]
    public void DecodePieces_ReconstructsMultiByteUtf8FallbackTokens()
    {
        // UTF-8 bytes for "đ" = 0xC4 0x91
        string?[] inverseVocab =
        [
            "<pad>",
            "<s>",
            "</s>",
            "<unk>",
            "<0xC4>",
            "<0x91>",
            "i",
        ];
        HashSet<int> special = [0, 1, 2, 3];

        var result = MarianTokenizer.DecodePieces([4, 5, 6, 2], inverseVocab, special);

        Assert.Equal("đi", result);
    }

    [Fact]
    public void DecodePieces_SkipsOutOfRangeAndSpecialIds()
    {
        string?[] inverseVocab = ["<pad>", "<s>", "</s>", "<unk>", "\u2581ok"];
        HashSet<int> special = [0, 1, 2, 3];

        Assert.Equal("ok", MarianTokenizer.DecodePieces([-1, 0, 3, 4, 99, 2], inverseVocab, special));
        Assert.Equal(string.Empty, MarianTokenizer.DecodePieces([0, 1, 2, 3], inverseVocab, special));
    }
}
