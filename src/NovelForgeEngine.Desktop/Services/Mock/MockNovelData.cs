using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Services.Mock;

/// <summary>
/// Holds all mock seed data and factory helpers used while the desktop UI is running in preview mode.
/// Replace this class with real EPUB/storage/sidecar services when wiring production persistence.
/// </summary>
internal static class MockNovelData
{
    private static readonly Uri SampleCoverUri = new("avares://NovelForgeEngine.Desktop/Assets/sample-cover.jpg");

    private static readonly Dictionary<string, AiDraft> SampleAiDrafts =
        new(StringComparer.Ordinal)
        {
            ["c6"] = new(
                "Chương 6: Thanh đăng trong cổ điện",
                "Sâu trong thạch điện tĩnh mịch lạ thường, duy chỉ ngọn thanh đăng trên án thờ vẫn cháy mãi không tắt.\n\nLâm Hiên bước tới vài bước, bỗng nghe sau lưng vang lên tiếng bước chân. Quay đầu nhìn lại, hóa ra là một nữ tử áo trắng.\n\n“Ngọn đèn này đã cháy suốt ngàn năm, ngươi chắc chắn muốn chạm vào nó chứ?” Nàng khẽ hỏi."),
            ["c7"] = new(
                "Chương 7: Kiếm ý sơ thành",
                "Dưới ánh sáng mờ ảo của ngọn thanh đăng, Lâm Hiên nhắm mắt khoanh chân ngồi thiền, trong thức hải vô số kiếm ảnh đan xen ngang dọc.\n\nMột nhịp thở, mười nhịp thở, trăm nhịp thở...\n\nKhi hắn mở mắt lần nữa, một luồng kiếm ý thanh lãnh lặng lẽ xuyên thủng vòm mái cổ điện."),
            ["c8"] = new(
                "Chương 8: Gió tuyết đường về",
                "Trước lúc bí cảnh khép lại, tuyết lớn bay mù mịt.\n\nLâm Hiên cất kỹ ngọc giản và cổ kiếm, bước lên cây cầu đá trở về; phía sau là di tích tiên gia dần chìm vào biển mây sương khói.\n\nHắn hiểu rằng con đường tu hành thực sự, giờ phút này mới chỉ bắt đầu."),
        };

    /// <summary>
    /// Gets the mock AI model display names shown in the translation view.
    /// </summary>
    public static IReadOnlyList<string> AvailableAiModels { get; } =
    [
        "HY-MT 1.5 7B (INT4 · đã nạp)",
        "Qwen 2.5 Novel 14B (Q4_K_M · đã nạp)",
        "Sakura 14B v1.0 (FP8 · khả dụng)",
    ];

    /// <summary>
    /// Creates the initial mock book library.
    /// </summary>
    public static ObservableCollection<BookProject> CreateInitialBooks()
    {
        var sampleCover = TryLoadSampleCover();
        return
        [
            CreateVanDaoTruongSinh(sampleCover),
            CreateThuongHaiNhatTuc(),
            CreateKiemLaiThienHa(),
            CreateMoVuThanhSon(),
        ];
    }

    /// <summary>
    /// Creates the initial mock edition history entries.
    /// </summary>
    public static ObservableCollection<HistoryEntry> CreateInitialHistory() =>
    [
        new("h1", "Vấn Đạo Trường Sinh — Bản dịch nháp 2", "EPUB", 8, "30/12/2026 17:15"),
        new("h2", "Vấn Đạo Trường Sinh — Chuẩn hóa Quyển 1", "EPUB", 4, "29/12/2026 22:08"),
        new("h3", "Thương Hải Nhất Túc — Hoàn tất", "EPUB", 142, "28/12/2026 19:40"),
    ];

    /// <summary>
    /// Creates the initial mock AI translation log entries.
    /// </summary>
    public static ObservableCollection<TranslationLogEntry> CreateInitialLogs() =>
    [
        new("17:28:12", "Tiến trình Novel Forge Engine sẵn sàng (stdin/stdout)", "ok"),
        new("17:28:12", "Model mặc định đã nạp: HY-MT 1.5 7B (INT4) — hỗ trợ zh → vi", "info"),
        new("17:29:04", "Phát hiện 3 chương chưa dịch trong danh sách hiện tại.", "normal"),
    ];

    /// <summary>
    /// Builds a mock imported <see cref="BookProject"/> with the right editable pane pre-filled from the original text.
    /// </summary>
    /// <param name="fileName">Imported EPUB file name.</param>
    /// <returns>The created mock book project and sanitized file name.</returns>
    public static (BookProject Book, string FileName) CreateImportedBook(string? fileName)
    {
        string safeName = string.IsNullOrWhiteSpace(fileName) ? "ebook_moi_nhap.epub" : fileName.Trim();
        string clean = safeName.EndsWith(".epub", StringComparison.OrdinalIgnoreCase)
            ? safeName[..^5]
            : safeName;
        clean = clean.Replace('_', ' ').Replace('-', ' ').Trim();
        if (string.IsNullOrWhiteSpace(clean))
            clean = "Ebook mới nhập";

        string stamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
        string volId = "vn" + stamp;
        string origTitle = "Chương 1 (mẫu)";
        string origContent = $"Nội dung mẫu trích xuất từ {safeName}";

        var chapter = new ChapterItem(
            id: "cn" + stamp,
            volumeId: volId,
            isSelected: true,
            status: ChapterStatus.Untranslated,
            origTitle: origTitle,
            origContent: origContent,
            transTitle: origTitle,
            transContent: origContent)
        { IsActive = true };

        var book = new BookProject(
            id: "b" + stamp,
            title: clean,
            author: "Chưa rõ",
            language: "vi",
            tags: "Mới nhập",
            description: $"Tệp nhập từ máy tính: {safeName}",
            sourceFile: safeName,
            updatedDisplay: "Vừa xong",
            updatedTimestamp: DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            displayChapterCount: 1,
            hasCover: false,
            coverDimLabel: "Trống",
            coverBitmap: null,
            volumes: [new VolumeItem(volId, "Quyển 1: Nội dung nhập", isExpanded: true)],
            chapters: [chapter],
            activeChapterId: chapter.Id);

        return (book, safeName);
    }

    /// <summary>
    /// Returns the mock AI draft translation for a chapter, if available.
    /// </summary>
    /// <param name="chapterId">Chapter identifier.</param>
    /// <returns>The sample draft, or <see langword="null"/> when none exists.</returns>
    public static AiDraft? TryGetAiDraft(string chapterId) =>
        SampleAiDrafts.GetValueOrDefault(chapterId);

    /// <summary>
    /// Returns a mock AI translation fallback when translating a chapter without a pre-baked draft.
    /// </summary>
    /// <param name="chapter">Target chapter.</param>
    /// <returns>Draft title and content.</returns>
    public static AiDraft GetOrCreateAiDraft(ChapterItem chapter)
    {
        ArgumentNullException.ThrowIfNull(chapter);
        if (SampleAiDrafts.TryGetValue(chapter.Id, out var draft))
            return draft;

        string title = string.IsNullOrWhiteSpace(chapter.TransTitle)
            ? $"[Bản dịch AI] {chapter.OrigTitle}"
            : chapter.TransTitle;
        string content = string.IsNullOrWhiteSpace(chapter.TransContent)
            ? "Bản dịch mẫu từ Novel Forge Engine cục bộ (chế độ xem trước giao diện)."
            : chapter.TransContent;
        return new AiDraft(title, content);
    }

    /// <summary>
    /// Creates a new timestamped mock history snapshot entry.
    /// </summary>
    /// <param name="bookTitle">Active book title.</param>
    /// <param name="selectedChapters">Selected chapter count.</param>
    public static HistoryEntry CreateHistorySnapshot(string? bookTitle, int selectedChapters)
    {
        string title = string.IsNullOrWhiteSpace(bookTitle) ? "Chưa đặt tên" : bookTitle;
        string id = "h" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
        string date = DateTime.Now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
        return new HistoryEntry(id, $"{title} — Bản lưu mới", "EPUB", selectedChapters, date);
    }

    private static Bitmap? TryLoadSampleCover()
    {
        try
        {
            if (Application.Current is null || !AssetLoader.Exists(SampleCoverUri))
                return null;

            using var stream = AssetLoader.Open(SampleCoverUri);
            return new Bitmap(stream);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or ArgumentException)
        {
            return null;
        }
    }

    private static BookProject CreateVanDaoTruongSinh(Bitmap? sampleCover) =>
        new(
            id: "b1",
            title: "Vấn Đạo Trường Sinh",
            author: "Lâm Hiên",
            language: "vi",
            tags: "Tiên hiệp, Kiếm đạo, Cổ điển",
            description: "Thiếu niên Lâm Hiên từ trấn nhỏ biên thùy bước vào con đường kiếm tu, giữa biển mây cuồn cuộn và trăm năm phong sương đi tìm một tia đạo quả trường sinh.",
            sourceFile: "van_dao_truong_sinh_raw.epub",
            updatedDisplay: "30/12/2026",
            updatedTimestamp: 1798620000,
            displayChapterCount: 8,
            hasCover: true,
            coverDimLabel: "864×1152",
            coverBitmap: sampleCover,
            volumes:
            [
                new("v1", "Quyển 1: Thanh Sơn Khởi Kiếm", isExpanded: true),
                new("v2", "Quyển 2: Vân Hải Tranh Phong", isExpanded: true),
            ],
            chapters:
            [
                new(
                    "c1", "v1", true, ChapterStatus.Edited,
                    "第1章 青山镇的少年",
                    "暮色四合，青山镇外的老松在风中微微摇曳。\n\n少年林轩背着一柄陈旧的铁剑，独自站在石崖边，远眺云海尽头那座隐约发光的玉塔。\n\n\"师父说过，大道三千，唯剑长青。\"他轻声自语，指尖缓缓拂过冰冷的剑鞘。\n\n山风骤起，吹散了崖边的薄雾，也吹动了他眉宇间未曾褪去的少年意气。",
                    "Chương 1: Thiếu niên trấn Thanh Sơn",
                    "Hoàng hôn buông xuống bốn phía, cây thông cổ thụ ngoài trấn Thanh Sơn khẽ lay động trong gió.\n\nThiếu niên Lâm Hiên đeo thanh thiết kiếm cũ kỹ sau lưng, lặng lẽ đứng bên vách đá, phóng tầm mắt nhìn về phía ngọn ngọc tháp ẩn hiện phát sáng nơi cuối biển mây.\n\n“Sư phụ từng nói, đại đạo ba ngàn, duy chỉ kiếm đạo trường thanh.” Hắn khẽ lẩm bẩm, đầu ngón tay chầm chậm vuốt qua vỏ kiếm lạnh lẽo.\n\nGió núi bất chợt nổi lên, thổi tan làn sương mỏng bên vách đá, cũng khơi dậy nét hào khí thiếu niên nơi đáy mắt hắn.")
                { IsActive = true },
                new(
                    "c2", "v1", true, ChapterStatus.Translated,
                    "第2章 残卷与旧剑",
                    "夜半时分，客栈二楼的油灯仍旧亮着。\n\n林轩摊开那卷泛黄的竹简，上面刻着几行模糊不清的古字：\"心如止水，剑随念动。\"\n\n他试着按残卷所述吐纳，丹田内果然涌起一丝微弱却清冽的暖流。",
                    "Chương 2: Tàn quyển và cổ kiếm",
                    "Nửa đêm canh ba, ngọn đèn dầu trên lầu hai khách điếm vẫn còn leo lét sáng.\n\nLâm Hiên trải cuộn thẻ tre ngả vàng ra mặt bàn, bên trên khắc mấy dòng cổ tự mờ nhạt: \"Tâm như chỉ thủy, kiếm tùy niệm động.\"\n\nHắn thử vận khí điều tức theo lời ghi trên tàn quyển, trong đan điền quả nhiên dâng lên một luồng ấm áp yếu ớt nhưng thanh khiết lạ thường."),
                new(
                    "c3", "v1", true, ChapterStatus.Translated,
                    "第3章 雾隐山门",
                    "三日后，林轩循着古道抵达雾隐峰脚下。\n\n石阶如练，直入云霄。山门处站着两名青衣弟子，目光如电。\n\n\"来者何人？可有宗门信物？\"",
                    "Chương 3: Sơn môn Vụ Ẩn",
                    "Ba ngày sau, Lâm Hiên men theo cổ đạo đến dưới chân đỉnh Vụ Ẩn.\n\nBậc đá trắng xóa trải dài thẳng lên tận mây xanh. Trước sơn môn có hai đệ tử áo xanh đứng gác, ánh mắt sắc bén như tia chớp.\n\n“Người tới là ai? Có mang theo tín vật tông môn không?”"),
                new(
                    "c4", "v1", true, ChapterStatus.Translated,
                    "第4章 外门大比",
                    "演武场上鼓声震天，数百名外门弟子齐聚于此。\n\n林轩抽到了三号签，对手是已入炼气四层的赵明。\n\n\"师弟，小心了！\"赵明长剑一抖，剑光如雨幕般压下。",
                    "Chương 4: Ngoại môn đại tỷ",
                    "Trên diễn võ trường tiếng trống vang rền, hàng trăm đệ tử ngoại môn tề tựu đông đủ.\n\nLâm Hiên bốc trúng thẻ số ba, đối thủ là Triệu Minh đã đạt Luyện Khí tầng bốn.\n\n“Sư đệ, cẩn thận đó!” Triệu Minh rung trường kiếm, kiếm quang như màn mưa đổ xuống."),
                new(
                    "c5", "v2", true, ChapterStatus.Translated,
                    "第5章 云海秘境开",
                    "半年后，云海秘境百年一度开启。\n\n金光撕裂长空，一座漂浮在苍穹之上的古老石殿缓缓显现。\n\n各大宗门的长老纷纷祭出飞舟，带着门下精锐疾驰而入。",
                    "Chương 5: Bí cảnh Vân Hải mở ra",
                    "Nửa năm sau, bí cảnh Vân Hải trăm năm một lần mở cửa.\n\nÁnh kim quang xé toạc bầu trời, một tòa cổ điện bằng đá lơ lửng giữa tầng không từ từ hiện ra.\n\nTrưởng lão các đại tông môn đồng loạt tế ra phi chu, dẫn theo đệ tử tinh anh lao nhanh vào trong."),
                CreatePrefilledUntranslated(
                    "c6", "v2",
                    "第6章 古殿青灯",
                    "石殿深处异常安静，唯有案上的一盏青灯长明不灭。\n\n林轩走近几步，忽然听见身后传来脚步声，回头看去，竟是一名素衣女子。\n\n\"这盏灯已燃了千年，你确定要碰它吗？\"她轻声问道。"),
                CreatePrefilledUntranslated(
                    "c7", "v2",
                    "第7章 剑意初成",
                    "在青灯微光的映照下，林轩闭目盘坐，识海中无数剑影交错纵横。\n\n一息，十息，百息……\n\n当他再次睁眼时，一缕清冷的剑意悄然冲破石殿穹顶。"),
                CreatePrefilledUntranslated(
                    "c8", "v2",
                    "第8章 归途风雪",
                    "秘境关闭前夕，大雪纷飞。\n\n林轩收好玉简与古剑，踏上归途的石桥，身后是渐渐隐没在云雾中的仙家遗迹。\n\n他知道，真正的修行之路，此刻才刚刚开始。"),
            ],
            activeChapterId: "c1",
            dictionaryEntries:
            [
                new("林轩", "Lâm Hiên"),
                new("青山镇", "Trấn Thanh Sơn"),
                new("雾隐峰", "Đỉnh Vụ Ẩn"),
                new("炼气四层", "Luyện Khí tầng bốn"),
                new("赵明", "Triệu Minh"),
                new("云海秘境", "Bí cảnh Vân Hải"),
                new("飞舟", "Phi chu"),
                new("玉简", "Ngọc giản"),
            ])
        { IsActive = true };

    private static BookProject CreateThuongHaiNhatTuc() =>
        new(
            id: "b2",
            title: "Thương Hải Nhất Túc",
            author: "Bạch Lộ",
            language: "vi",
            tags: "Huyền huyễn, Phiêu lưu, Cổ đại",
            description: "Từ một hạt kê giữa biển lớn, một thư sinh trẻ bước lên con tàu buôn vượt Đông Hải đi tìm dấu vết của cổ đảo đã biến mất trăm năm trước.",
            sourceFile: "thuong_hai_nhat_tuc.epub",
            updatedDisplay: "28/12/2026",
            updatedTimestamp: 1798447200,
            displayChapterCount: 142,
            hasCover: false,
            coverDimLabel: "Trống",
            coverBitmap: null,
            volumes: [new("v2_1", "Quyển 1: Đông Hải Khởi Hàng", isExpanded: true)],
            chapters:
            [
                new(
                    "t1", "v2_1", true, ChapterStatus.Translated,
                    "第1章 潮声入梦",
                    "春末的码头总是带着咸湿的海风。\n\n白露背着一筐旧书，站在破旧的木栈道上，听着潮水一下下拍打船身。\n\n\"客官，这艘船天亮就开，您真要去东海？\"老船夫叼着烟斗问道。",
                    "Chương 1: Tiếng triều vào mộng",
                    "Bến cảng cuối xuân luôn phảng phất mùi gió biển mặn mòi.\n\nBạch Lộ đeo một gùi sách cũ, đứng trên cầu gỗ mục nát, lắng nghe tiếng sóng triều từng đợt vỗ vào mạn thuyền.\n\n“Khách quan, con thuyền này trời sáng là nhổ neo, ngài thật sự muốn ra Đông Hải sao?” Lão lái đò ngậm tẩu thuốc hỏi.")
                { IsActive = true },
                CreatePrefilledUntranslated(
                    "t2", "v2_1",
                    "第2章 雾中孤灯",
                    "航行第三夜，海面忽然起了一层厚重的白雾。\n\n船头挂着的铜灯只能照出三尺见方，远处的海浪却异常平静。"),
            ],
            activeChapterId: "t1",
            dictionaryEntries:
            [
                new("白露", "Bạch Lộ"),
                new("东海", "Đông Hải"),
            ]);

    private static BookProject CreateKiemLaiThienHa() =>
        new(
            id: "b3",
            title: "Kiếm Lai Thiên Hạ",
            author: "Trần Bình",
            language: "vi",
            tags: "Kiếm hiệp, Tiên hiệp",
            description: "Từ ngõ nhỏ Ngưu Gia, thiếu niên giữ đạo lý trong tâm cầm kiếm bước ra thiên hạ.",
            sourceFile: "kiem_lai_thien_ha.epub",
            updatedDisplay: "25/12/2026",
            updatedTimestamp: 1798188000,
            displayChapterCount: 56,
            hasCover: false,
            coverDimLabel: "Trống",
            coverBitmap: null,
            volumes: [new("v3_1", "Quyển 1: Long Tuyền Khởi Phong", isExpanded: true)],
            chapters:
            [
                new(
                    "k1", "v3_1", true, ChapterStatus.Translated,
                    "第1章 惊蛰",
                    "二月二，龙抬头。小镇檐下的风铃叮当作响。",
                    "Chương 1: Kinh Trập",
                    "Mùng hai tháng hai, rồng ngẩng đầu. Chuông gió dưới mái hiên trấn nhỏ khẽ ngân vang.")
                { IsActive = true },
            ],
            activeChapterId: "k1",
            dictionaryEntries:
            [
                new("惊蛰", "Kinh Trập"),
                new("龙泉", "Long Tuyền"),
            ]);

    private static BookProject CreateMoVuThanhSon() =>
        new(
            id: "b4",
            title: "Mộ Vũ Thanh Sơn",
            author: "Tô Mặc",
            language: "vi",
            tags: "Cổ phong, Ngôn tình, Huyền ảo",
            description: "Cơn mưa chiều phủ kín Thanh Sơn, lưu giữ lời ước cũ từ một trăm năm trước.",
            sourceFile: "mo_vu_thanh_son.epub",
            updatedDisplay: "20/12/2026",
            updatedTimestamp: 1797756000,
            displayChapterCount: 24,
            hasCover: false,
            coverDimLabel: "Trống",
            coverBitmap: null,
            volumes: [new("v4_1", "Quyển 1: Sơn Vũ Dục Lai", isExpanded: true)],
            chapters:
            [
                new(
                    "m1", "v4_1", true, ChapterStatus.Untranslated,
                    "第1章 暮雨初歇",
                    "山雨初歇，青石阶上浮起一层淡淡的水汽。",
                    "第1章 暮雨初歇",
                    "山雨初歇，青石阶上浮起一层淡淡的水汽。")
                { IsActive = true },
            ],
            activeChapterId: "m1",
            dictionaryEntries:
            [
                new("青山", "Thanh Sơn"),
                new("暮雨", "Mộ Vũ"),
            ]);

    private static ChapterItem CreatePrefilledUntranslated(
        string id,
        string volumeId,
        string origTitle,
        string origContent) =>
        new(id, volumeId, true, ChapterStatus.Untranslated, origTitle, origContent, origTitle, origContent);
}
