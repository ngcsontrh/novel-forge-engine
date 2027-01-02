using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.ComponentModel;

namespace NovelForgeEngine.Desktop.Localization;

/// <summary>
/// Per-instance localized UI strings backed by native .NET XML <c>.resx</c> resources
/// (<c>Strings.resx</c>, <c>Strings.en.resx</c>, <c>Strings.zh-Hans.resx</c>) and
/// <see cref="ResourceManager"/> satellite assemblies.
/// </summary>
internal sealed class AppStrings : ObservableObject
{
    private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly CultureInfo EnCulture = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo ZhHansCulture = CultureInfo.GetCultureInfo("zh-Hans");
    private static readonly ResourceManager Resources =
        new("NovelForgeEngine.Desktop.Resources.Strings", typeof(AppStrings).Assembly);

    private int _languageIndex;
    private CultureInfo _culture = ViCulture;

    /// <summary>Gets the active language index (<c>0</c> = vi, <c>1</c> = en, <c>2</c> = zh-Hans).</summary>
    public int LanguageIndex => _languageIndex;

    /// <summary>Gets the active culture used for resource lookup and number formatting.</summary>
    public CultureInfo ActiveCulture => _culture;

    /// <summary>
    /// Updates the active UI language and notifies all compiled bindings to refresh.
    /// </summary>
    /// <param name="languageIndex">Target language index (<c>0</c> = Tiếng Việt, <c>1</c> = English, <c>2</c> = 简体中文).</param>
    public void SetLanguage(int languageIndex)
    {
        int normalized = Math.Clamp(languageIndex, 0, 2);
        if (_languageIndex == normalized)
            return;

        _languageIndex = normalized;
        _culture = normalized switch
        {
            1 => EnCulture,
            2 => ZhHansCulture,
            _ => ViCulture,
        };
        OnPropertyChanged(string.Empty);
    }

    private string Get([CallerMemberName] string key = "") =>
        Resources.GetString(key, _culture) ?? key;

    private string FormatResource(string key, params object[] args) =>
        string.Format(_culture, Resources.GetString(key, _culture) ?? key, args);

    // ===== COMMON & SHELL (MainWindow) =====

    /// <summary>Gets the theme toggle tooltip.</summary>
    public string ThemeToggleTooltip => Get();

    /// <summary>Gets the light theme label for the toggle button.</summary>
    public string ThemeLightShort => Get();

    /// <summary>Gets the dark theme label for the toggle button.</summary>
    public string ThemeDarkShort => Get();

    /// <summary>Gets the minimize window tooltip.</summary>
    public string WindowMinimizeTooltip => Get();

    /// <summary>Gets the maximize/restore window tooltip.</summary>
    public string WindowMaximizeTooltip => Get();

    /// <summary>Gets the close window tooltip.</summary>
    public string WindowCloseTooltip => Get();

    /// <summary>Gets the collapse/expand sidebar menu tooltip.</summary>
    public string NavCollapseTooltip => Get();

    /// <summary>Gets the top navigation section header.</summary>
    public string NavSectionProject => Get();

    /// <summary>Gets the secondary navigation section header.</summary>
    public string NavSectionPipeline => Get();

    /// <summary>Gets the Library navigation item label.</summary>
    public string NavImport => Get();

    /// <summary>Gets the Workspace navigation item label.</summary>
    public string NavWorkspace => Get();

    /// <summary>Gets the AI Translation navigation item label.</summary>
    public string NavTranslation => Get();

    /// <summary>Gets the Export navigation item label.</summary>
    public string NavExport => Get();

    /// <summary>Gets the History navigation item label.</summary>
    public string NavHistory => Get();

    /// <summary>Gets the Settings navigation item label.</summary>
    public string NavSettings => Get();

    /// <summary>Gets the unsaved changes banner button text.</summary>
    public string FinishEditing => Get();

    /// <summary>Gets the confirm dialog cancel button text.</summary>
    public string Cancel => Get();

    /// <summary>Gets the default confirm dialog title.</summary>
    public string ConfirmTitle => Get();

    /// <summary>Gets the default confirm dialog OK label.</summary>
    public string Ok => Get();

    /// <summary>Gets the delete action label.</summary>
    public string Delete => Get();

    /// <summary>Gets the active book title bar fallback.</summary>
    public string NoBookSelected => Get();

    /// <summary>Gets the default ready status bar text.</summary>
    public string ReadyStatus => Get();

    /// <summary>Gets the bottom status bar engine online text.</summary>
    public string StatusBarEngineOnline => Get();

    /// <summary>Gets the bottom status bar engine offline text.</summary>
    public string StatusBarEngineOffline => Get();

    /// <summary>Gets the edition state label when dirty.</summary>
    public string EditionDirty => Get();

    /// <summary>Gets the edition state label when saved.</summary>
    public string EditionSaved => Get();

    // ===== IMPORT & LIBRARY VIEW =====

    /// <summary>Gets the Import &amp; Library page title.</summary>
    public string ImportPageTitle => Get();

    /// <summary>Gets the Import &amp; Library page subtitle.</summary>
    public string ImportPageSubtitle => Get();

    /// <summary>Gets the dropzone headline.</summary>
    public string DropzoneTitle => Get();

    /// <summary>Gets the dropzone description.</summary>
    public string DropzoneDescription => Get();

    /// <summary>Gets the pick ebook button text.</summary>
    public string PickEbookButton => Get();

    /// <summary>Gets the loaded chapters stat tile title.</summary>
    public string StatLoadedChapters => Get();

    /// <summary>Gets the AI translation progress stat tile title.</summary>
    public string StatTranslationProgress => Get();

    /// <summary>Gets the edition status stat tile title.</summary>
    public string StatEditionState => Get();

    /// <summary>Gets the library grid header title.</summary>
    public string AllBooks => Get();

    /// <summary>Gets the library search input placeholder.</summary>
    public string LibrarySearchPlaceholder => Get();

    /// <summary>Gets the sort label.</summary>
    public string SortLabel => Get();

    /// <summary>Gets sort option 0.</summary>
    public string SortNewest => Get();

    /// <summary>Gets sort option 1.</summary>
    public string SortTitleAsc => Get();

    /// <summary>Gets sort option 2.</summary>
    public string SortTitleDesc => Get();

    /// <summary>Gets sort option 3.</summary>
    public string SortChaptersDesc => Get();

    /// <summary>Gets sort option 4.</summary>
    public string SortChaptersAsc => Get();

    /// <summary>Gets sort option 5.</summary>
    public string SortAuthorAsc => Get();

    /// <summary>Gets the delete book tooltip.</summary>
    public string DeleteBookTooltip => Get();

    // ===== WORKSPACE VIEW =====

    /// <summary>Gets the workspace sidebar toggle tooltip.</summary>
    public string ToggleSidebarTooltip => Get();

    /// <summary>Gets the format selected chapters button label.</summary>
    public string FormatSelected => Get();

    /// <summary>Gets the format selected chapters tooltip.</summary>
    public string FormatSelectedTooltip => Get();

    /// <summary>Gets the delete selected chapters tooltip.</summary>
    public string DeleteSelectedTooltip => Get();

    /// <summary>Gets the save button label.</summary>
    public string Save => Get();

    /// <summary>Gets the metadata &amp; cover pivot tab label.</summary>
    public string TabMetadata => Get();

    /// <summary>Gets the dictionary pivot tab label.</summary>
    public string TabDictionary => Get();

    /// <summary>Gets the chapter search placeholder.</summary>
    public string ChapterSearchPlaceholder => Get();

    /// <summary>Gets the select all chapters tooltip.</summary>
    public string SelectAllTooltip => Get();

    /// <summary>Gets filter option: All.</summary>
    public string FilterAll => Get();

    /// <summary>Gets filter option: Translated.</summary>
    public string FilterTranslated => Get();

    /// <summary>Gets filter option: Untranslated.</summary>
    public string FilterUntranslated => Get();

    /// <summary>Gets filter option: Edited.</summary>
    public string FilterEdited => Get();

    /// <summary>Gets the empty filtered volume notice.</summary>
    public string NoMatchingChapters => Get();

    /// <summary>Gets the TOC legend text for Edited.</summary>
    public string LegendEdited => Get();

    /// <summary>Gets the TOC legend text for Translated.</summary>
    public string LegendTranslated => Get();

    /// <summary>Gets the TOC legend text for Untranslated.</summary>
    public string LegendUntranslated => Get();

    /// <summary>Gets the placeholder text when a book has no cover.</summary>
    public string NoCoverPlaceholder => Get();

    /// <summary>Gets the cover label.</summary>
    public string CoverImageLabel => Get();

    /// <summary>Gets the pick cover tooltip.</summary>
    public string PickCoverTooltip => Get();

    /// <summary>Gets the crop cover for Kindle tooltip.</summary>
    public string FitCoverTooltip => Get();

    /// <summary>Gets the restore original cover tooltip.</summary>
    public string RestoreCoverTooltip => Get();

    /// <summary>Gets the remove cover tooltip.</summary>
    public string RemoveCoverTooltip => Get();

    /// <summary>Gets the book title field label.</summary>
    public string BookTitleLabel => Get();

    /// <summary>Gets the book author field label.</summary>
    public string BookAuthorLabel => Get();

    /// <summary>Gets the book language field label.</summary>
    public string BookLanguageLabel => Get();

    /// <summary>Gets language option: Vietnamese.</summary>
    public string LangViFull => Get();

    /// <summary>Gets language option: Chinese.</summary>
    public string LangZhFull => Get();

    /// <summary>Gets language option: English.</summary>
    public string LangEnFull => Get();

    /// <summary>Gets the tags field label.</summary>
    public string TagsLabel => Get();

    /// <summary>Gets the tags comma hint.</summary>
    public string TagsHint => Get();

    /// <summary>Gets the description field label.</summary>
    public string DescriptionLabel => Get();

    /// <summary>Gets the dictionary table mode button label.</summary>
    public string DictTableMode => Get();

    /// <summary>Gets the dictionary raw mode button label.</summary>
    public string DictRawMode => Get();

    /// <summary>Gets the dictionary search placeholder.</summary>
    public string DictSearchPlaceholder => Get();

    /// <summary>Gets the quick-add dictionary tooltip.</summary>
    public string DictAddTooltip => Get();

    /// <summary>Gets the dictionary raw mode hint.</summary>
    public string DictRawHint => Get();

    /// <summary>Gets the dictionary delete entry tooltip.</summary>
    public string DictDeleteTooltip => Get();

    /// <summary>Gets the dictionary raw editor placeholder.</summary>
    public string DictRawPlaceholder => Get();

    /// <summary>Gets the import .txt dictionary button label.</summary>
    public string DictImportTxt => Get();

    /// <summary>Gets the import .txt dictionary tooltip.</summary>
    public string DictImportTxtTooltip => Get();

    /// <summary>Gets the manual save dictionary button label.</summary>
    public string DictSave => Get();

    /// <summary>Gets the manual save dictionary button tooltip.</summary>
    public string DictSaveTooltip => Get();

    /// <summary>Gets the previous chapter tooltip.</summary>
    public string PrevChapterTooltip => Get();

    /// <summary>Gets the next chapter tooltip.</summary>
    public string NextChapterTooltip => Get();

    /// <summary>Gets the translate current chapter button label.</summary>
    public string TranslateThisChapter => Get();

    /// <summary>Gets the format current chapter button label.</summary>
    public string Format => Get();

    /// <summary>Gets the format current chapter tooltip.</summary>
    public string FormatChapterTooltip => Get();

    /// <summary>Gets the restore button label.</summary>
    public string Restore => Get();

    /// <summary>Gets the delete chapter button label.</summary>
    public string DeleteChapter => Get();

    /// <summary>Gets the save chapter button label.</summary>
    public string SaveChapter => Get();

    /// <summary>Gets the original text header.</summary>
    public string OriginalTextHeader => Get();

    /// <summary>Gets the side-by-side comparison footer label.</summary>
    public string SideBySideFooter => Get();

    /// <summary>Gets the editable text header.</summary>
    public string EditableTextHeader => Get();

    /// <summary>Gets the translated title placeholder.</summary>
    public string TransTitlePlaceholder => Get();

    /// <summary>Gets the translated body placeholder.</summary>
    public string TransContentPlaceholder => Get();

    /// <summary>Gets the editor synced status text.</summary>
    public string EditorSynced => Get();

    /// <summary>Gets the editor saved status text.</summary>
    public string EditorSaved => Get();

    /// <summary>Gets the editor dirty status text.</summary>
    public string EditorUnsavedChapter => Get();

    /// <summary>Gets the editor formatted-unsaved status text.</summary>
    public string EditorFormattedUnsaved => Get();

    /// <summary>Gets the editor restored-unsaved status text.</summary>
    public string EditorRestoredUnsaved => Get();

    /// <summary>Gets the editor translated-unsaved status text.</summary>
    public string EditorAiTranslatedUnsaved => Get();

    // ===== TRANSLATION VIEW =====

    /// <summary>Gets the Translation page title.</summary>
    public string TranslationPageTitle => Get();

    /// <summary>Gets the Translation page subtitle.</summary>
    public string TranslationPageSubtitle => Get();

    /// <summary>Gets the check engine button label.</summary>
    public string CheckEngine => Get();

    /// <summary>Gets the local IPC protocol label.</summary>
    public string LocalProtocolLabel => Get();

    /// <summary>Gets the source language label.</summary>
    public string SourceLanguage => Get();

    /// <summary>Gets the target language label.</summary>
    public string TargetLanguage => Get();

    /// <summary>Gets the available AI model label.</summary>
    public string AvailableAiModelLabel => Get();

    /// <summary>Gets the model management card title.</summary>
    public string ModelAndBatchTitle => Get();

    /// <summary>Gets the batch size label.</summary>
    public string BatchSizeLabel => Get();

    /// <summary>Gets the batch size hint.</summary>
    public string BatchSizeHint => Get();

    /// <summary>Gets the log console title.</summary>
    public string LogConsoleTitle => Get();

    /// <summary>Gets the clear logs button text.</summary>
    public string ClearLogs => Get();

    /// <summary>Gets the installed badge label for model catalog items.</summary>
    public string ModelInstalled => Get();

    /// <summary>Gets the missing badge label for model catalog items.</summary>
    public string ModelNotInstalled => Get();

    /// <summary>Gets the re-download button label for installed models.</summary>
    public string ModelRedownload => Get();

    /// <summary>Gets the download button label for missing models.</summary>
    public string ModelDownload => Get();

    /// <summary>Gets the model hint for a catalog entry.</summary>
    /// <param name="modelId">Model preset ID.</param>
    /// <param name="dtype">Model dtype.</param>
    public string GetModelHint(string modelId, string dtype) =>
        Resources.GetString($"ModelHint_{modelId}_{dtype}", _culture) ?? string.Empty;

    /// <summary>Gets the engine unchecked badge text.</summary>
    public string EngineNotChecked => Get();

    /// <summary>Gets the engine checking badge text.</summary>
    public string EngineChecking => Get();

    /// <summary>Gets the engine ready badge text.</summary>
    public string EngineReady => Get();

    /// <summary>Gets the engine unhealthy badge text.</summary>
    public string EngineUnhealthy => Get();

    /// <summary>Gets the engine error badge text.</summary>
    public string EngineError => Get();

    /// <summary>Gets the engine disconnected badge text.</summary>
    public string EngineDisconnected => Get();

    // ===== EXPORT VIEW =====

    /// <summary>Gets the Export page title.</summary>
    public string ExportPageTitle => Get();

    /// <summary>Gets the book selector label.</summary>
    public string ExportBookLabel => Get();

    /// <summary>Gets the include cover toggle title.</summary>
    public string IncludeCoverTitle => Get();

    /// <summary>Gets the include cover toggle description.</summary>
    public string IncludeCoverDesc => Get();

    /// <summary>Gets the compress cover toggle title.</summary>
    public string CompressCoverTitle => Get();

    /// <summary>Gets the compress cover toggle description.</summary>
    public string CompressCoverDesc => Get();

    /// <summary>Gets the max cover width label.</summary>
    public string MaxWidthLabel => Get();

    /// <summary>Gets max width option 0.</summary>
    public string MaxWidth400 => Get();

    /// <summary>Gets max width option 1.</summary>
    public string MaxWidth600 => Get();

    /// <summary>Gets max width option 2.</summary>
    public string MaxWidth800 => Get();

    /// <summary>Gets max width option 3.</summary>
    public string MaxWidth1000 => Get();

    /// <summary>Gets the JPEG quality label.</summary>
    public string JpegQualityLabel => Get();

    /// <summary>Gets JPEG quality option 0.</summary>
    public string Jpeg55 => Get();

    /// <summary>Gets JPEG quality option 1.</summary>
    public string Jpeg70 => Get();

    /// <summary>Gets JPEG quality option 2.</summary>
    public string Jpeg85 => Get();

    /// <summary>Gets the EPUB compression level label.</summary>
    public string ZipCompressionLabel => Get();

    /// <summary>Gets ZIP compression option 0.</summary>
    public string Zip9 => Get();

    /// <summary>Gets ZIP compression option 1.</summary>
    public string Zip6 => Get();

    /// <summary>Gets ZIP compression option 2.</summary>
    public string Zip1 => Get();

    /// <summary>Gets the split section title.</summary>
    public string SplitSectionTitle => Get();

    /// <summary>Gets the split section description.</summary>
    public string SplitSectionDesc => Get();

    /// <summary>Gets the split mode label.</summary>
    public string SplitModeLabel => Get();

    /// <summary>Gets split mode option 0.</summary>
    public string SplitNone => Get();

    /// <summary>Gets split mode option 1.</summary>
    public string SplitByChapters => Get();

    /// <summary>Gets split mode option 2.</summary>
    public string SplitByParts => Get();

    /// <summary>Gets the export summary card title.</summary>
    public string ExportSummaryTitle => Get();

    /// <summary>Gets the summary row: Book.</summary>
    public string SummaryBook => Get();

    /// <summary>Gets the summary row: Chapters.</summary>
    public string SummaryChapters => Get();

    /// <summary>Gets the summary row: Translated.</summary>
    public string SummaryTranslated => Get();

    /// <summary>Gets the summary row: Cover.</summary>
    public string SummaryCover => Get();

    /// <summary>Gets the summary row: ZIP level.</summary>
    public string SummaryZip => Get();

    /// <summary>Gets the summary row: Format.</summary>
    public string SummaryFormat => Get();

    /// <summary>Gets the export EPUB button label.</summary>
    public string ExportEpubButton => Get();

    /// <summary>Gets the export ZIP button label.</summary>
    public string ExportZipButton => Get();

    // ===== HISTORY VIEW =====

    /// <summary>Gets the History page title.</summary>
    public string HistoryPageTitle => Get();

    /// <summary>Gets the History page subtitle (SQLite storage).</summary>
    public string HistoryPageSubtitle => Get();

    /// <summary>Gets the history table column: Name.</summary>
    public string HistoryColTitle => Get();

    /// <summary>Gets the history table column: Source.</summary>
    public string HistoryColSource => Get();

    /// <summary>Gets the history table column: Chapters.</summary>
    public string HistoryColChapters => Get();

    /// <summary>Gets the history table column: Updated.</summary>
    public string HistoryColDate => Get();

    /// <summary>Gets the history table column: Actions.</summary>
    public string HistoryColActions => Get();

    /// <summary>Gets the reopen snapshot button label.</summary>
    public string HistoryReopen => Get();

    /// <summary>Gets the overwrite snapshot button label.</summary>
    public string HistoryOverwrite => Get();

    // ===== SETTINGS VIEW =====

    /// <summary>Gets the Settings page title.</summary>
    public string SettingsPageTitle => Get();

    /// <summary>Gets the Settings page subtitle.</summary>
    public string SettingsPageSubtitle => Get();

    /// <summary>Gets the theme setting title.</summary>
    public string SettingThemeTitle => Get();

    /// <summary>Gets the theme setting description.</summary>
    public string SettingThemeDesc => Get();

    /// <summary>Gets theme option: Light.</summary>
    public string ThemeLightOption => Get();

    /// <summary>Gets theme option: Dark.</summary>
    public string ThemeDarkOption => Get();

    /// <summary>Gets the editor font size setting title.</summary>
    public string SettingFontSizeTitle => Get();

    /// <summary>Gets the editor font size setting description.</summary>
    public string SettingFontSizeDesc => Get();

    /// <summary>Gets the editor line height setting title.</summary>
    public string SettingLineHeightTitle => Get();

    /// <summary>Gets the editor line height setting description.</summary>
    public string SettingLineHeightDesc => Get();

    /// <summary>Gets the Traditional-to-Simplified conversion setting title.</summary>
    public string SettingEnableT2STitle => Get();

    /// <summary>Gets the Traditional-to-Simplified conversion setting description.</summary>
    public string SettingEnableT2SDesc => Get();

    /// <summary>Gets the version row title.</summary>
    public string SettingVersionTitle => Get();

    // ===== FORMATTED DYNAMIC STRINGS =====

    /// <summary>Formats the language-changed toast message.</summary>
    /// <param name="langName">Native language display name.</param>
    public string FormatLanguageChanged(string langName) => FormatResource("LanguageChangedFormat", langName);

    /// <summary>Formats the TOC pivot label with chapter count.</summary>
    /// <param name="count">Total chapters.</param>
    public string FormatTocPivot(int count) => FormatResource("TocPivotFormat", count);

    /// <summary>Formats the batch translate button text.</summary>
    /// <param name="selectedCount">Number of selected chapters.</param>
    public string FormatBatchTranslate(int selectedCount) => FormatResource("BatchTranslateFormat", selectedCount);

    /// <summary>Formats the delete selected chapters button label.</summary>
    /// <param name="selectedCount">Number of selected chapters.</param>
    public string FormatDeleteSelected(int selectedCount) => selectedCount > 0
        ? FormatResource("DeleteSelectedCountFormat", selectedCount)
        : Get("DeleteSelectedEmpty");

    /// <summary>Formats the volumes count tile subtitle.</summary>
    /// <param name="volumeCount">Volume count.</param>
    public string FormatVolumesCount(int volumeCount) => volumeCount <= 0
        ? Get("VolumesCountEmpty")
        : FormatResource("VolumesCountFormat", volumeCount);

    /// <summary>Formats the selected chapters export hint.</summary>
    /// <param name="selected">Selected count.</param>
    /// <param name="total">Total count.</param>
    public string FormatSelectedHint(int selected, int total) => FormatResource("SelectedHintFormat", selected, total);

    /// <summary>Formats the TOC footer summary.</summary>
    /// <param name="selected">Selected count.</param>
    /// <param name="total">Total count.</param>
    public string FormatChaptersSummary(int selected, int total) => FormatResource("ChaptersSummaryFormat", selected, total);

    /// <summary>Formats the status bar chapter ratio.</summary>
    /// <param name="selected">Selected count.</param>
    /// <param name="total">Total count.</param>
    public string FormatStatusBarChapters(int selected, int total) => FormatResource("StatusBarChaptersFormat", selected, total);

    /// <summary>Gets the workspace strip metadata placeholder when no book is loaded.</summary>
    public string WorkspaceStripEmpty => Get();

    /// <summary>Formats the workspace strip metadata line.</summary>
    /// <param name="author">Author name.</param>
    /// <param name="selected">Selected count.</param>
    /// <param name="total">Total count.</param>
    /// <param name="sourceFile">Source file name.</param>
    public string FormatWorkspaceStripMeta(string author, int selected, int total, string sourceFile)
    {
        string displayAuthor = string.IsNullOrWhiteSpace(author) ? Get("UnknownAuthor") : author;
        return FormatResource("WorkspaceStripMetaFormat", displayAuthor, selected, total, sourceFile);
    }

    /// <summary>Formats the metadata source file line.</summary>
    /// <param name="sourceFile">Source file name.</param>
    public string FormatMetaSource(string sourceFile) => FormatResource("MetaSourceFormat", sourceFile);

    /// <summary>Gets the empty cover dimensions badge label.</summary>
    public string CoverDimEmpty => Get();

    /// <summary>Gets the active book badge label on library cards.</summary>
    public string BookBadgeActive => Get();

    /// <summary>Gets the saved book badge label on library cards.</summary>
    public string BookBadgeSaved => Get();

    /// <summary>Gets the chapter unit suffix for compact labels.</summary>
    public string ChapterUnit => Get();

    /// <summary>Formats the original character count footer.</summary>
    /// <param name="chars">Character count.</param>
    public string FormatCharCount(int chars) =>
        FormatResource("CharCountFormat", chars.ToString("N0", _languageIndex == 0 ? ViCulture : CultureInfo.InvariantCulture));

    /// <summary>Formats the translated word count footer.</summary>
    /// <param name="words">Word count.</param>
    public string FormatWordCount(int words) =>
        FormatResource("WordCountFormat", words.ToString("N0", _languageIndex == 0 ? ViCulture : CultureInfo.InvariantCulture));

    /// <summary>Formats the dictionary footer count label.</summary>
    /// <param name="filtered">Filtered entry count.</param>
    /// <param name="total">Total entry count.</param>
    /// <param name="isFiltered">Whether a search query is active.</param>
    public string FormatDictionaryCount(int filtered, int total, bool isFiltered) => isFiltered
        ? FormatResource("DictionaryCountFilteredFormat", filtered, total)
        : FormatResource("DictionaryCountFormat", total);

    /// <summary>Formats the batch size badge label.</summary>
    /// <param name="batchSize">Batch size.</param>
    public string FormatBatchSize(int batchSize) => FormatResource("BatchSizeFormat", batchSize);

    /// <summary>Gets the export cover summary when no cover is embedded.</summary>
    public string ExportCoverNone => Get();

    /// <summary>Gets the export cover summary when keeping original image.</summary>
    public string ExportCoverOriginal => Get();

    /// <summary>Formats the export ZIP level summary.</summary>
    /// <param name="level">Compression level.</param>
    public string FormatExportZipLevel(int level) => FormatResource("ExportZipLevelFormat", level);

    /// <summary>Formats the export chapter count summary.</summary>
    /// <param name="count">Selected chapter count.</param>
    public string FormatExportCount(int count) => FormatResource("ExportCountFormat", count);

    /// <summary>Gets the split value label when splitting by part count.</summary>
    public string SplitValueLabelParts => Get();

    /// <summary>Gets the split value label when splitting by chapters per part.</summary>
    public string SplitValueLabelChapters => Get();

    /// <summary>Formats the single-file split preview sentence.</summary>
    /// <param name="selected">Selected chapter count.</param>
    public string FormatSplitSingle(int selected) => FormatResource("SplitSingleFormat", selected);

    /// <summary>Formats the multi-file split preview sentence.</summary>
    /// <param name="parts">Estimated part count.</param>
    /// <param name="perPart">Estimated chapters per part.</param>
    public string FormatSplitMultiple(int parts, int perPart) => FormatResource("SplitMultipleFormat", parts, perPart);

    /// <summary>Gets the toast shown when saving without an active book.</summary>
    public string ToastNoBookToSave => Get();

    /// <summary>Gets the saved edition toast/status text.</summary>
    public string ToastSaved => Get();

    /// <summary>Formats the restored history snapshot status line.</summary>
    /// <param name="title">Snapshot title.</param>
    public string FormatHistoryRestoredStatus(string title) => FormatResource("HistoryRestoredStatusFormat", title);

    /// <summary>Formats the restored history snapshot toast message.</summary>
    /// <param name="title">Snapshot title.</param>
    public string FormatHistoryRestoredToast(string title) => FormatResource("HistoryRestoredToastFormat", title);

    /// <summary>Formats the legacy history entry toast (no stored snapshot JSON, book still exists).</summary>
    /// <param name="bookTitle">Book title.</param>
    public string FormatHistoryLegacyOpened(string bookTitle) => FormatResource("HistoryLegacyOpenedFormat", bookTitle);

    /// <summary>Gets the toast shown when a history snapshot has no restorable data or book.</summary>
    public string ToastHistoryUnavailable => Get();

    /// <summary>Gets the toast shown when overwriting a history snapshot succeeds.</summary>
    public string ToastHistoryOverwritten => Get();

    /// <summary>Gets the toast shown when deleting a history snapshot succeeds.</summary>
    public string ToastHistoryDeleted => Get();

    /// <summary>Gets the overwrite history dialog title.</summary>
    public string DialogOverwriteHistoryTitle => Get();

    /// <summary>Gets the overwrite history dialog message.</summary>
    public string DialogOverwriteHistoryMessage => Get();

    /// <summary>Gets the delete history dialog title.</summary>
    public string DialogDeleteHistoryTitle => Get();

    /// <summary>Gets the delete history dialog message.</summary>
    public string DialogDeleteHistoryMessage => Get();

    /// <summary>Gets the status text when no books exist in SQLite.</summary>
    public string StatusEmptyLibrary => Get();

    /// <summary>Formats the status text after loading books from SQLite.</summary>
    /// <param name="count">Number of loaded books.</param>
    public string FormatLoadedBooksStatus(int count) => FormatResource("LoadedBooksStatusFormat", count);

    /// <summary>Gets the untranslated chapter subtitle.</summary>
    public string ChapterStatusUntranslated => Get();

    /// <summary>Gets the translated chapter subtitle.</summary>
    public string ChapterStatusTranslated => Get();

    /// <summary>Gets the edited chapter subtitle.</summary>
    public string ChapterStatusEdited => Get();

    // ===== ADDITIONAL WORKSPACE, LIBRARY, DICTIONARY, EXPORT, ENGINE & PICKER STRINGS =====

    /// <summary>Formats SQLite save error status.</summary>
    /// <param name="error">Error message.</param>
    public string FormatSaveSqliteErrorStatus(string error) => FormatResource("SaveSqliteErrorStatusFormat", error);

    /// <summary>Formats SQLite save error toast.</summary>
    /// <param name="error">Error message.</param>
    public string FormatSaveErrorToast(string error) => FormatResource("SaveErrorToastFormat", error);

    /// <summary>Formats SQLite load error status.</summary>
    /// <param name="error">Error message.</param>
    public string FormatLoadSqliteErrorStatus(string error) => FormatResource("LoadSqliteErrorStatusFormat", error);

    /// <summary>Formats SQLite load error toast.</summary>
    /// <param name="error">Error message.</param>
    public string FormatLoadSqliteErrorToast(string error) => FormatResource("LoadSqliteErrorToastFormat", error);

    // Dictionary
    /// <summary>Gets the empty dictionary source toast.</summary>
    public string DictEmptySourceToast => Get();
    /// <summary>Formats dictionary entry added status.</summary>
    /// <param name="source">Source term.</param>
    /// <param name="target">Target term.</param>
    public string FormatDictAddedStatus(string source, string target) => FormatResource("DictAddedStatusFormat", source, target);
    /// <summary>Formats dictionary entry added toast.</summary>
    /// <param name="source">Source term.</param>
    /// <param name="target">Target term.</param>
    public string FormatDictAddedToast(string source, string target) => FormatResource("DictAddedToastFormat", source, target);
    /// <summary>Formats dictionary entry deleted status.</summary>
    /// <param name="source">Deleted source term.</param>
    public string FormatDictDeletedStatus(string source) => FormatResource("DictDeletedStatusFormat", source);
    /// <summary>Formats dictionary updated status.</summary>
    /// <param name="count">Entry count.</param>
    public string FormatDictUpdatedStatus(int count) => FormatResource("DictUpdatedStatusFormat", count);
    /// <summary>Formats dictionary updated from raw mode toast.</summary>
    /// <param name="count">Entry count.</param>
    public string FormatDictUpdatedRawToast(int count) => FormatResource("DictUpdatedRawToastFormat", count);
    /// <summary>Gets dictionary auto-saved status.</summary>
    public string DictAutoSavedStatus => Get();
    /// <summary>Gets dictionary unsaved status.</summary>
    public string DictUnsavedStatus => Get();
    /// <summary>Formats dictionary saved toast.</summary>
    /// <param name="count">Entry count.</param>
    public string FormatDictSavedToast(int count) => FormatResource("DictSavedToastFormat", count);
    /// <summary>Gets toast shown when importing dictionary without an open book.</summary>
    public string DictOpenBookFirstToast => Get();
    /// <summary>Formats dictionary merged status.</summary>
    /// <param name="count">Merged entry count.</param>
    /// <param name="fileCount">Number of files.</param>
    public string FormatDictMergedStatus(int count, int fileCount) => FormatResource("DictMergedStatusFormat", count, fileCount);
    /// <summary>Formats dictionary merged toast.</summary>
    /// <param name="count">Merged entry count.</param>
    /// <param name="fileCount">Number of files.</param>
    public string FormatDictMergedToast(int count, int fileCount) => FormatResource("DictMergedToastFormat", count, fileCount);
    /// <summary>Gets dictionary import cancelled status.</summary>
    public string DictImportCancelledStatus => Get();
    /// <summary>Formats dictionary import error status.</summary>
    /// <param name="error">Error message.</param>
    public string FormatDictImportErrorStatus(string error) => FormatResource("DictImportErrorStatusFormat", error);
    /// <summary>Formats dictionary import error toast.</summary>
    /// <param name="error">Error message.</param>
    public string FormatDictImportErrorToast(string error) => FormatResource("DictImportErrorToastFormat", error);

    // Library & Import
    /// <summary>Gets invalid ebook path toast.</summary>
    public string ImportInvalidPathToast => Get();
    /// <summary>Gets ebook extracting status.</summary>
    public string ImportExtractingStatus => Get();
    /// <summary>Formats ebook saving status.</summary>
    /// <param name="chapterCount">Number of chapters.</param>
    public string FormatImportSavingStatus(int chapterCount) => FormatResource("ImportSavingStatusFormat", chapterCount);
    /// <summary>Formats ebook import success status.</summary>
    /// <param name="chapterCount">Number of chapters.</param>
    /// <param name="sourceFile">Source file name.</param>
    public string FormatImportSuccessStatus(int chapterCount, string sourceFile) => FormatResource("ImportSuccessStatusFormat", chapterCount, sourceFile);
    /// <summary>Formats ebook import success toast.</summary>
    /// <param name="title">Book title.</param>
    /// <param name="chapterCount">Number of chapters.</param>
    public string FormatImportSuccessToast(string title, int chapterCount) => FormatResource("ImportSuccessToastFormat", title, chapterCount);
    /// <summary>Gets ebook import cancelled status.</summary>
    public string ImportCancelledStatus => Get();
    /// <summary>Formats ebook import error status.</summary>
    /// <param name="error">Error message.</param>
    public string FormatImportErrorStatus(string error) => FormatResource("ImportErrorStatusFormat", error);
    /// <summary>Formats ebook import error toast.</summary>
    /// <param name="error">Error message.</param>
    public string FormatImportErrorToast(string error) => FormatResource("ImportErrorToastFormat", error);
    /// <summary>Gets delete book dialog title.</summary>
    public string DialogDeleteBookTitle => Get();
    /// <summary>Formats delete book dialog message.</summary>
    /// <param name="title">Book title.</param>
    public string FormatDialogDeleteBookMessage(string title) => FormatResource("DialogDeleteBookMessageFormat", title);
    /// <summary>Formats book deleted status.</summary>
    /// <param name="title">Book title.</param>
    public string FormatBookDeletedStatus(string title) => FormatResource("BookDeletedStatusFormat", title);
    /// <summary>Formats book deleted toast.</summary>
    /// <param name="title">Book title.</param>
    public string FormatBookDeletedToast(string title) => FormatResource("BookDeletedToastFormat", title);
    /// <summary>Formats book delete error status.</summary>
    /// <param name="error">Error message.</param>
    public string FormatBookDeleteErrorStatus(string error) => FormatResource("BookDeleteErrorStatusFormat", error);
    /// <summary>Formats book delete error toast.</summary>
    /// <param name="error">Error message.</param>
    public string FormatBookDeleteErrorToast(string error) => FormatResource("BookDeleteErrorToastFormat", error);
    /// <summary>Formats book switched toast.</summary>
    /// <param name="title">Book title.</param>
    public string FormatBookSwitchedToast(string title) => FormatResource("BookSwitchedToastFormat", title);

    // Workspace Chapters & Cover
    /// <summary>Gets delete chapter dialog title.</summary>
    public string DialogDeleteChapterTitle => Get();
    /// <summary>Formats delete chapter dialog message.</summary>
    /// <param name="title">Chapter title.</param>
    public string FormatDialogDeleteChapterMessage(string title) => FormatResource("DialogDeleteChapterMessageFormat", title);
    /// <summary>Formats chapter deleted status.</summary>
    /// <param name="title">Chapter title.</param>
    public string FormatChapterDeletedStatus(string title) => FormatResource("ChapterDeletedStatusFormat", title);
    /// <summary>Gets chapter deleted toast.</summary>
    public string ChapterDeletedToast => Get();
    /// <summary>Gets delete selected chapters dialog title.</summary>
    public string DialogDeleteSelectedTitle => Get();
    /// <summary>Formats delete selected chapters dialog message.</summary>
    /// <param name="count">Selected count.</param>
    public string FormatDialogDeleteSelectedMessage(int count) => FormatResource("DialogDeleteSelectedMessageFormat", count);
    /// <summary>Formats selected chapters deleted status.</summary>
    /// <param name="count">Deleted count.</param>
    public string FormatSelectedDeletedStatus(int count) => FormatResource("SelectedDeletedStatusFormat", count);
    /// <summary>Formats selected chapters deleted toast.</summary>
    /// <param name="count">Deleted count.</param>
    public string FormatSelectedDeletedToast(int count) => FormatResource("SelectedDeletedToastFormat", count);
    /// <summary>Gets cover updated toast.</summary>
    public string CoverUpdatedToast => Get();
    /// <summary>Gets remove cover dialog title.</summary>
    public string DialogRemoveCoverTitle => Get();
    /// <summary>Gets remove cover dialog message.</summary>
    public string DialogRemoveCoverMessage => Get();
    /// <summary>Gets remove cover dialog confirm label.</summary>
    public string DialogRemoveCoverOk => Get();
    /// <summary>Gets cover removed toast.</summary>
    public string CoverRemovedToast => Get();
    /// <summary>Gets cover restored toast.</summary>
    public string CoverRestoredToast => Get();
    /// <summary>Gets toast when original book has no cover.</summary>
    public string CoverNoOriginalToast => Get();
    /// <summary>Gets toast when cropping without a cover.</summary>
    public string CoverMissingForCropToast => Get();
    /// <summary>Gets toast when cover processing fails.</summary>
    public string CoverProcessErrorToast => Get();
    /// <summary>Formats toast when cover already matches Kindle aspect ratio.</summary>
    /// <param name="width">Width in px.</param>
    /// <param name="height">Height in px.</param>
    public string FormatCoverAlreadyKindleToast(int width, int height) => FormatResource("CoverAlreadyKindleToastFormat", width, height);
    /// <summary>Formats toast after cropping cover to Kindle aspect ratio.</summary>
    /// <param name="width">Width in px.</param>
    /// <param name="height">Height in px.</param>
    public string FormatCoverCroppedKindleToast(int width, int height) => FormatResource("CoverCroppedKindleToastFormat", width, height);
    /// <summary>Gets single-chapter format toast.</summary>
    public string FormatSingleToast => Get();
    /// <summary>Formats selected chapters formatted status.</summary>
    /// <param name="count">Formatted chapter count.</param>
    public string FormatFormatSelectedStatus(int count) => FormatResource("FormatSelectedStatusFormat", count);
    /// <summary>Formats selected chapters formatted toast.</summary>
    /// <param name="count">Formatted chapter count.</param>
    public string FormatFormatSelectedToast(int count) => FormatResource("FormatSelectedToastFormat", count);
    /// <summary>Gets restore original dialog title.</summary>
    public string DialogRestoreOriginalTitle => Get();
    /// <summary>Gets restore original dialog message.</summary>
    public string DialogRestoreOriginalMessage => Get();
    /// <summary>Formats chapter saved status.</summary>
    /// <param name="title">Chapter title.</param>
    public string FormatChapterSavedStatus(string title) => FormatResource("ChapterSavedStatusFormat", title);
    /// <summary>Gets chapter saved toast.</summary>
    public string ChapterSavedToast => Get();
    /// <summary>Gets toast when translating without engine.</summary>
    public string TranslateNoEngineToast => Get();
    /// <summary>Formats single-chapter translating status.</summary>
    /// <param name="title">Chapter title.</param>
    public string FormatTranslateRunningStatus(string title) => FormatResource("TranslateRunningStatusFormat", title);
    /// <summary>Gets single-chapter translate done toast.</summary>
    public string TranslateDoneToast => Get();
    /// <summary>Formats single-chapter translate done status.</summary>
    /// <param name="title">Chapter title.</param>
    /// <param name="elapsedMs">Elapsed milliseconds.</param>
    public string FormatTranslateDoneStatus(string title, long elapsedMs) => FormatResource("TranslateDoneStatusFormat", title, elapsedMs);
    /// <summary>Gets single-chapter translate cancelled status.</summary>
    public string TranslateCancelledStatus => Get();
    /// <summary>Formats single-chapter translate error status.</summary>
    /// <param name="error">Error message.</param>
    public string FormatTranslateErrorStatus(string error) => FormatResource("TranslateErrorStatusFormat", error);
    /// <summary>Formats single-chapter translate error toast.</summary>
    /// <param name="error">Error message.</param>
    public string FormatTranslateErrorToast(string error) => FormatResource("TranslateErrorToastFormat", error);

    // Engine, Batch & Download
    /// <summary>Gets engine disconnected log text.</summary>
    public string EngineDisconnectedLog => Get();
    /// <summary>Gets engine disconnected toast text.</summary>
    public string EngineDisconnectedToast => Get();
    /// <summary>Formats engine check OK log text.</summary>
    /// <param name="modelCount">Model count.</param>
    public string FormatEngineCheckOkLog(int modelCount) => FormatResource("EngineCheckOkLogFormat", modelCount);
    /// <summary>Gets engine ready toast text.</summary>
    public string EngineReadyToast => Get();
    /// <summary>Gets engine unhealthy log text.</summary>
    public string EngineUnhealthyLog => Get();
    /// <summary>Gets engine unhealthy toast text.</summary>
    public string EngineUnhealthyToast => Get();
    /// <summary>Formats engine error log text.</summary>
    /// <param name="error">Error message.</param>
    public string FormatEngineErrorLog(string error) => FormatResource("EngineErrorLogFormat", error);
    /// <summary>Formats engine error toast text.</summary>
    /// <param name="error">Error message.</param>
    public string FormatEngineErrorToast(string error) => FormatResource("EngineErrorToastFormat", error);
    /// <summary>Gets batch no chapters toast.</summary>
    public string BatchNoChaptersToast => Get();
    /// <summary>Gets batch no engine toast.</summary>
    public string BatchNoEngineToast => Get();
    /// <summary>Formats batch start log text.</summary>
    /// <param name="count">Target count.</param>
    /// <param name="batchSize">Batch size.</param>
    public string FormatBatchStartLog(int count, int batchSize) => FormatResource("BatchStartLogFormat", count, batchSize);
    /// <summary>Formats batch chapter done log.</summary>
    /// <param name="title">Chapter title.</param>
    public string FormatBatchChapterDoneLog(string title) => FormatResource("BatchChapterDoneLogFormat", title);
    /// <summary>Formats batch done status text.</summary>
    /// <param name="total">Total count.</param>
    public string FormatBatchDoneStatus(int total) => FormatResource("BatchDoneStatusFormat", total);
    /// <summary>Formats batch done log text.</summary>
    /// <param name="total">Total count.</param>
    public string FormatBatchDoneLog(int total) => FormatResource("BatchDoneLogFormat", total);
    /// <summary>Formats batch done toast text.</summary>
    /// <param name="total">Total count.</param>
    public string FormatBatchDoneToast(int total) => FormatResource("BatchDoneToastFormat", total);
    /// <summary>Formats batch error log text.</summary>
    /// <param name="error">Error message.</param>
    public string FormatBatchErrorLog(string error) => FormatResource("BatchErrorLogFormat", error);
    /// <summary>Formats batch error toast text.</summary>
    /// <param name="error">Error message.</param>
    public string FormatBatchErrorToast(string error) => FormatResource("BatchErrorToastFormat", error);
    /// <summary>Gets download no engine status.</summary>
    public string DownloadNoEngineStatus => Get();
    /// <summary>Gets download no engine toast.</summary>
    public string DownloadNoEngineToast => Get();
    /// <summary>Formats download preparing status.</summary>
    /// <param name="model">Model id.</param>
    /// <param name="dtype">Dtype.</param>
    public string FormatDownloadPreparingStatus(string model, string dtype) => FormatResource("DownloadPreparingStatusFormat", model, dtype);
    /// <summary>Formats download start log.</summary>
    /// <param name="model">Model id.</param>
    /// <param name="dtype">Dtype.</param>
    public string FormatDownloadStartLog(string model, string dtype) => FormatResource("DownloadStartLogFormat", model, dtype);
    /// <summary>Formats download skipped file progress.</summary>
    /// <param name="file">File name.</param>
    /// <param name="index">1-based index.</param>
    /// <param name="count">Total file count.</param>
    public string FormatDownloadSkippedProgress(string file, int index, int count) => FormatResource("DownloadSkippedProgressFormat", file, index, count);
    /// <summary>Formats download file progress.</summary>
    /// <param name="file">File name.</param>
    /// <param name="index">1-based index.</param>
    /// <param name="count">Total file count.</param>
    /// <param name="percent">Percent.</param>
    public string FormatDownloadFileProgress(string file, int index, int count, int percent) => FormatResource("DownloadFileProgressFormat", file, index, count, percent);
    /// <summary>Formats download completed status.</summary>
    /// <param name="model">Model id.</param>
    /// <param name="dtype">Dtype.</param>
    /// <param name="downloaded">Downloaded files.</param>
    /// <param name="skipped">Skipped files.</param>
    public string FormatDownloadDoneStatus(string model, string dtype, int downloaded, int skipped) => FormatResource("DownloadDoneStatusFormat", model, dtype, downloaded, skipped);
    /// <summary>Formats download completed log.</summary>
    /// <param name="model">Model id.</param>
    /// <param name="dtype">Dtype.</param>
    /// <param name="directory">Output directory.</param>
    public string FormatDownloadDoneLog(string model, string dtype, string directory) => FormatResource("DownloadDoneLogFormat", model, dtype, directory);
    /// <summary>Formats download completed toast.</summary>
    /// <param name="model">Model id.</param>
    /// <param name="dtype">Dtype.</param>
    public string FormatDownloadDoneToast(string model, string dtype) => FormatResource("DownloadDoneToastFormat", model, dtype);
    /// <summary>Gets download cancelled status.</summary>
    public string DownloadCancelledStatus => Get();
    /// <summary>Formats download cancelled log.</summary>
    /// <param name="model">Model id.</param>
    /// <param name="dtype">Dtype.</param>
    public string FormatDownloadCancelledLog(string model, string dtype) => FormatResource("DownloadCancelledLogFormat", model, dtype);
    /// <summary>Formats download error status.</summary>
    /// <param name="error">Error message.</param>
    public string FormatDownloadErrorStatus(string error) => FormatResource("DownloadErrorStatusFormat", error);
    /// <summary>Formats download error log.</summary>
    /// <param name="model">Model id.</param>
    /// <param name="dtype">Dtype.</param>
    /// <param name="error">Error message.</param>
    public string FormatDownloadErrorLog(string model, string dtype, string error) => FormatResource("DownloadErrorLogFormat", model, dtype, error);
    /// <summary>Formats download error toast.</summary>
    /// <param name="error">Error message.</param>
    public string FormatDownloadErrorToast(string error) => FormatResource("DownloadErrorToastFormat", error);

    // Export
    /// <summary>Gets toast when exporting without selected chapters.</summary>
    public string ExportNoChaptersToast => Get();
    /// <summary>Gets EPUB packing status.</summary>
    public string ExportEpubPackingStatus => Get();
    /// <summary>Gets EPUB multi-part packing status.</summary>
    public string ExportEpubPartsPackingStatus => Get();
    /// <summary>Formats EPUB part progress status.</summary>
    /// <param name="partNumber">Part number.</param>
    /// <param name="totalParts">Total parts.</param>
    public string FormatExportEpubPartProgress(int partNumber, int totalParts) => FormatResource("ExportEpubPartProgressFormat", partNumber, totalParts);
    /// <summary>Gets EPUB empty toast.</summary>
    public string ExportEpubEmptyToast => Get();
    /// <summary>Formats EPUB exported status.</summary>
    /// <param name="fileName">File name.</param>
    /// <param name="chapterCount">Chapter count.</param>
    public string FormatExportEpubDoneStatus(string fileName, int chapterCount) => FormatResource("ExportEpubDoneStatusFormat", fileName, chapterCount);
    /// <summary>Formats EPUB exported toast.</summary>
    /// <param name="fileName">File name.</param>
    /// <param name="chapterCount">Chapter count.</param>
    public string FormatExportEpubDoneToast(string fileName, int chapterCount) => FormatResource("ExportEpubDoneToastFormat", fileName, chapterCount);
    /// <summary>Formats EPUB multi-part status.</summary>
    /// <param name="partCount">Part count.</param>
    /// <param name="targetDir">Target directory.</param>
    public string FormatExportEpubMultiStatus(int partCount, string targetDir) => FormatResource("ExportEpubMultiStatusFormat", partCount, targetDir);
    /// <summary>Formats EPUB multi-part toast.</summary>
    /// <param name="partCount">Part count.</param>
    /// <param name="chapterCount">Chapter count.</param>
    public string FormatExportEpubMultiToast(int partCount, int chapterCount) => FormatResource("ExportEpubMultiToastFormat", partCount, chapterCount);
    /// <summary>Formats EPUB folder export status.</summary>
    /// <param name="partCount">Part count.</param>
    /// <param name="chapterCount">Chapter count.</param>
    public string FormatExportEpubFolderStatus(int partCount, int chapterCount) => FormatResource("ExportEpubFolderStatusFormat", partCount, chapterCount);
    /// <summary>Formats EPUB folder export toast.</summary>
    /// <param name="partCount">Part count.</param>
    public string FormatExportEpubFolderToast(int partCount) => FormatResource("ExportEpubFolderToastFormat", partCount);
    /// <summary>Gets EPUB export cancelled text.</summary>
    public string ExportEpubCancelled => Get();
    /// <summary>Formats EPUB export error status.</summary>
    /// <param name="error">Error message.</param>
    public string FormatExportEpubErrorStatus(string error) => FormatResource("ExportEpubErrorStatusFormat", error);
    /// <summary>Formats EPUB export error toast.</summary>
    /// <param name="error">Error message.</param>
    public string FormatExportEpubErrorToast(string error) => FormatResource("ExportEpubErrorToastFormat", error);
    /// <summary>Gets ZIP packing status.</summary>
    public string ExportZipPackingStatus => Get();
    /// <summary>Formats ZIP exported status.</summary>
    /// <param name="fileName">File name.</param>
    /// <param name="chapterCount">Chapter count.</param>
    public string FormatExportZipDoneStatus(string fileName, int chapterCount) => FormatResource("ExportZipDoneStatusFormat", fileName, chapterCount);
    /// <summary>Formats ZIP exported toast.</summary>
    /// <param name="fileName">File name.</param>
    /// <param name="chapterCount">Chapter count.</param>
    public string FormatExportZipDoneToast(string fileName, int chapterCount) => FormatResource("ExportZipDoneToastFormat", fileName, chapterCount);
    /// <summary>Gets ZIP export cancelled text.</summary>
    public string ExportZipCancelled => Get();
    /// <summary>Formats ZIP export error status.</summary>
    /// <param name="error">Error message.</param>
    public string FormatExportZipErrorStatus(string error) => FormatResource("ExportZipErrorStatusFormat", error);
    /// <summary>Formats ZIP export error toast.</summary>
    /// <param name="error">Error message.</param>
    public string FormatExportZipErrorToast(string error) => FormatResource("ExportZipErrorToastFormat", error);
    /// <summary>Gets untitled book fallback label.</summary>
    public string UntitledBook => Get();

    // Pickers
    /// <summary>Gets invalid dropped ebook toast.</summary>
    public string DropInvalidEbookToast => Get();
    /// <summary>Gets ebook open picker title.</summary>
    public string PickerEbookTitle => Get();
    /// <summary>Gets all supported ebooks filter label.</summary>
    public string PickerAllEbooksLabel => Get();
    /// <summary>Gets cover image picker title.</summary>
    public string PickerCoverTitle => Get();
    /// <summary>Gets dictionary picker title.</summary>
    public string PickerDictTitle => Get();
    /// <summary>Gets dictionary file type filter label.</summary>
    public string PickerDictFileType => Get();
    /// <summary>Formats EPUB multi-part folder picker title.</summary>
    /// <param name="partCount">Part count.</param>
    public string FormatPickerExportEpubFolder(int partCount) => FormatResource("PickerExportEpubFolderFormat", partCount);
    /// <summary>Gets save EPUB picker title.</summary>
    public string PickerSaveEpubTitle => Get();
    /// <summary>Gets save ZIP picker title.</summary>
    public string PickerSaveZipTitle => Get();

    /// <summary>Gets batch cancelled status label.</summary>
    public string BatchCancelledLabel => Get();

    /// <summary>Formats unsupported language pair warning.</summary>
    /// <param name="supportedPairs">Comma-separated supported pairs.</param>
    public string FormatUnsupportedLanguagePair(string supportedPairs) =>
        FormatResource("UnsupportedLanguagePairFormat", supportedPairs);

    // Updates
    /// <summary>Gets check for updates button text.</summary>
    public string CheckForUpdates => Get();
    /// <summary>Gets download update button text.</summary>
    public string DownloadUpdate => Get();
    /// <summary>Gets restart and install button text.</summary>
    public string RestartAndInstall => Get();
    /// <summary>Gets checking for updates status text.</summary>
    public string UpdateChecking => Get();
    /// <summary>Gets up-to-date status text.</summary>
    public string UpdateUpToDate => Get();
    /// <summary>Formats update available status text.</summary>
    /// <param name="version">Latest version string.</param>
    public string FormatUpdateAvailable(string version) => FormatResource("UpdateAvailableFormat", version);
    /// <summary>Formats update downloading status text.</summary>
    /// <param name="percent">Download percent.</param>
    public string FormatUpdateDownloading(int percent) => FormatResource("UpdateDownloadingFormat", percent);
    /// <summary>Gets update ready to install status text.</summary>
    public string UpdateReadyToInstall => Get();
    /// <summary>Gets update cancelled status text.</summary>
    public string UpdateCancelled => Get();
    /// <summary>Formats update check error text.</summary>
    /// <param name="error">Error message.</param>
    public string FormatUpdateCheckError(string error) => FormatResource("UpdateCheckErrorFormat", error);
    /// <summary>Formats update download error text.</summary>
    /// <param name="error">Error message.</param>
    public string FormatUpdateDownloadError(string error) => FormatResource("UpdateDownloadErrorFormat", error);
    /// <summary>Formats update apply error text.</summary>
    /// <param name="error">Error message.</param>
    public string FormatUpdateApplyError(string error) => FormatResource("UpdateApplyErrorFormat", error);
    /// <summary>Gets update service unavailable text.</summary>
    public string UpdateServiceUnavailable => Get();
    /// <summary>Gets the compression settings card title on the Export page.</summary>
    public string CompressionSectionTitle => Get();
    /// <summary>Gets the compression settings card description on the Export page.</summary>
    public string CompressionSectionDesc => Get();
    /// <summary>Gets the export single TXT button label.</summary>
    public string ExportTxtButton => Get();
    /// <summary>Gets save TXT picker title.</summary>
    public string PickerSaveTxtTitle => Get();
    /// <summary>Gets status text while building a single TXT file.</summary>
    public string ExportTxtBuildingStatus => Get();
    /// <summary>Formats status text after single TXT export completes.</summary>
    /// <param name="fileName">Output file name.</param>
    /// <param name="chapterCount">Exported chapter count.</param>
    public string FormatExportTxtDoneStatus(string fileName, int chapterCount) => FormatResource("ExportTxtDoneStatusFormat", fileName, chapterCount);
    /// <summary>Formats toast text after single TXT export completes.</summary>
    /// <param name="fileName">Output file name.</param>
    /// <param name="chapterCount">Exported chapter count.</param>
    public string FormatExportTxtDoneToast(string fileName, int chapterCount) => FormatResource("ExportTxtDoneToastFormat", fileName, chapterCount);
    /// <summary>Gets status/toast text when single TXT export is cancelled.</summary>
    public string ExportTxtCancelled => Get();
    /// <summary>Formats status text on single TXT export error.</summary>
    /// <param name="error">Error message.</param>
    public string FormatExportTxtErrorStatus(string error) => FormatResource("ExportTxtErrorStatusFormat", error);
    /// <summary>Formats toast text on single TXT export error.</summary>
    /// <param name="error">Error message.</param>
    public string FormatExportTxtErrorToast(string error) => FormatResource("ExportTxtErrorToastFormat", error);
    /// <summary>Gets the short button label for picking a cover image.</summary>
    public string CoverPickLabel => Get();
    /// <summary>Gets the short button label for cropping a cover to Kindle ratio.</summary>
    public string CoverCropLabel => Get();
    /// <summary>Gets the short button label for restoring the original cover image.</summary>
    public string CoverRestoreLabel => Get();
    /// <summary>Gets the short button label for removing the cover image.</summary>
    public string CoverRemoveLabel => Get();
    /// <summary>Gets chapter search scope option: title and content.</summary>
    public string SearchScopeTitleAndContent => Get();
    /// <summary>Gets chapter search scope option: title only.</summary>
    public string SearchScopeTitle => Get();
    /// <summary>Gets chapter search scope option: content only.</summary>
    public string SearchScopeContent => Get();
    /// <summary>Gets the toggle button label for editor find &amp; replace.</summary>
    public string EditorFindReplaceToggle => Get();
    /// <summary>Gets the tooltip for editor find &amp; replace toggle.</summary>
    public string EditorFindReplaceTooltip => Get();
    /// <summary>Gets the placeholder for the editor find text box.</summary>
    public string EditorFindPlaceholder => Get();
    /// <summary>Gets the placeholder for the editor replace text box.</summary>
    public string EditorReplacePlaceholder => Get();
    /// <summary>Gets the tooltip for finding the previous match.</summary>
    public string EditorFindPrevTooltip => Get();
    /// <summary>Gets the tooltip for finding the next match.</summary>
    public string EditorFindNextTooltip => Get();
    /// <summary>Gets the tooltip for toggling case-sensitive matching.</summary>
    public string EditorFindMatchCaseTooltip => Get();
    /// <summary>Gets the button label to replace the current match.</summary>
    public string EditorReplaceOne => Get();
    /// <summary>Gets the button label to replace all matches.</summary>
    public string EditorReplaceAll => Get();
    /// <summary>Gets the tooltip for closing the find &amp; replace bar.</summary>
    public string EditorCloseFindTooltip => Get();
    /// <summary>Gets the label shown when find yields zero matches.</summary>
    public string EditorFindNoMatches => Get();
    /// <summary>Gets the toast shown when replace finds no matching text.</summary>
    public string EditorReplaceNoMatchesToast => Get();
    /// <summary>Gets the toast shown after replacing a single occurrence.</summary>
    public string EditorReplacedOneToast => Get();
    /// <summary>Formats the toast shown after replacing all occurrences.</summary>
    /// <param name="count">Number of replaced occurrences.</param>
    public string FormatEditorReplacedAllToast(int count) => FormatResource("EditorReplacedAllToastFormat", count);
    /// <summary>Gets editor find scope option: current chapter.</summary>
    public string EditorFindScopeCurrent => Get();
    /// <summary>Gets editor find scope option: all chapters.</summary>
    public string EditorFindScopeAll => Get();
    /// <summary>Formats match counter text when searching across all chapters.</summary>
    /// <param name="current">1-based active match index.</param>
    /// <param name="total">Total match count.</param>
    /// <param name="chapterCount">Distinct matched chapter count.</param>
    public string FormatEditorFindStatusAll(int current, int total, int chapterCount) =>
        FormatResource("EditorFindStatusAllFormat", current, total, chapterCount);
    /// <summary>Gets confirmation dialog title for replacing across all chapters.</summary>
    public string EditorReplaceAllConfirmTitle => Get();
    /// <summary>Formats confirmation dialog message for replacing across all chapters.</summary>
    /// <param name="count">Total match count.</param>
    /// <param name="findText">Query text.</param>
    /// <param name="replaceText">Replacement text.</param>
    /// <param name="chapterCount">Affected chapter count.</param>
    public string FormatEditorReplaceAllConfirmMessage(int count, string findText, string replaceText, int chapterCount) =>
        FormatResource("EditorReplaceAllConfirmMessageFormat", count, findText, replaceText, chapterCount);
    /// <summary>Formats toast text after replacing across multiple chapters.</summary>
    /// <param name="count">Total replaced occurrences.</param>
    /// <param name="chapterCount">Number of modified chapters.</param>
    public string FormatEditorReplacedAllChaptersToast(int count, int chapterCount) =>
        FormatResource("EditorReplacedAllChaptersToastFormat", count, chapterCount);
    /// <summary>Gets placeholder text for the book-wide find input.</summary>
    public string BookFindPlaceholder => Get();
    /// <summary>Gets tooltip text for the book-wide find &amp; replace toggle button.</summary>
    public string BookFindReplaceTooltip => Get();
}
