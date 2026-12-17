using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace FileNexus.App;

/// <summary>Looks up UI text in the Qt translation files taken over from v1.x.</summary>
public static partial class Loc
{
    public static readonly (string Code, string Name)[] Languages =
        [("ko", "한국어"), ("en", "English"), ("ja", "日本語"), ("zh_cn", "简体中文"), ("zh_tw", "繁體中文")];

    private static Dictionary<(string Context, string Source), string> _table = [];

    public static string Language { get; private set; } = "en";
    public static event Action? Changed;

    public static void Use(string language)
    {
        Language = Languages.Any(l => l.Code == language) ? language : "en";
        _table = [];
        foreach (var file in new[] { "fns", "help" })
        {
            using var s = typeof(Loc).Assembly.GetManifestResourceStream($"{file}_{Language}.ts")!;
            foreach (var context in XDocument.Load(s).Root!.Elements("context"))
                foreach (var m in context.Elements("message"))
                    if ((string?)m.Element("translation") is { Length: > 0 } text)
                        _table[((string)context.Element("name")!, (string)m.Element("source")!)] = text;
        }
        Changed?.Invoke();
    }

    public static string Detect()
    {
        var name = CultureInfo.CurrentCulture.Name;
        if (name.StartsWith("ko")) return "ko";
        if (name.StartsWith("ja")) return "ja";
        if (!name.StartsWith("zh")) return "en";
        return name.Contains("TW") || name.Contains("HK") || name.Contains("Hant") ? "zh_tw" : "zh_cn";
    }

    /// <summary>Translated text with %1, %2 … filled in. Falls back to the English source.</summary>
    public static string Tr(string context, string source, params object[] args)
    {
        if (!_table.TryGetValue((context, source), out var text))
            text = Added.TryGetValue(source, out var t) && t.TryGetValue(Language, out var own) ? own : source;
        text = text.Replace("&&", "&");
        return args.Length == 0 ? text : Placeholder().Replace(text, m =>
            m.ValueSpan[1] - '1' is var i && i >= 0 && i < args.Length ? Convert.ToString(args[i], CultureInfo.InvariantCulture)! : m.Value);
    }

    /// <summary>Without a leading emoji, which WPF would draw as a plain outline.</summary>
    public static string Plain(string text) => LeadingSymbols().Replace(text, "");

    [GeneratedRegex(@"%\d")] private static partial Regex Placeholder();
    [GeneratedRegex(@"^[\p{So}\p{Cs}\uFE0F\s]+")] private static partial Regex LeadingSymbols();

    /// <summary>Text that did not exist in v1.x.</summary>
    private static readonly Dictionary<string, Dictionary<string, string>> Added = new()
    {
        [FolderUse] = new()
        {
            ["ko"] = "결과를 저장할 기본 폴더입니다. 탭에서 따로 정한 폴더는 바뀌지 않습니다.",
            ["ja"] = "結果を保存する既定のフォルダです。タブで個別に指定したフォルダは変わりません。",
            ["zh_cn"] = "保存结果的默认文件夹。各标签页中单独指定的文件夹不会改变。",
            ["zh_tw"] = "儲存結果的預設資料夾。各分頁中單獨指定的資料夾不會改變。",
        },
        [BadFolder] = new()
        {
            ["ko"] = "이 폴더는 쓸 수 없습니다. 지금은 %1 폴더를 씁니다.",
            ["ja"] = "このフォルダは使用できません。現在は %1 を使用しています。",
            ["zh_cn"] = "无法使用此文件夹。当前使用 %1。",
            ["zh_tw"] = "無法使用此資料夾。目前使用 %1。",
        },
        [KeyRule] = new()
        {
            ["ko"] = "Ctrl 또는 Alt와 함께 누르거나 F1~F24 키를 쓸 수 있습니다. 다른 탭에서 쓰는 단축키를 고르면 서로 맞바꿉니다.",
            ["ja"] = "CtrlまたはAltとの組み合わせ、もしくはF1～F24キーを使用できます。他のタブのショートカットを選ぶと、互いに入れ替わります。",
            ["zh_cn"] = "可使用与 Ctrl 或 Alt 的组合键，或 F1～F24 键。如果选择其他标签页的快捷键，两者会互换。",
            ["zh_tw"] = "可使用與 Ctrl 或 Alt 的組合鍵，或 F1～F24 鍵。如果選擇其他分頁的快速鍵，兩者會互換。",
        },
        [LicenseText] = new() { ["ko"] = "라이선스 전문", ["ja"] = "ライセンス全文", ["zh_cn"] = "许可证全文", ["zh_tw"] = "授權條款全文" },
        [BlankTitle] = new()
        {
            ["ko"] = "비워두면 파일 이름을 사용", ["ja"] = "空欄の場合はファイル名を使用", ["zh_cn"] = "留空则使用文件名", ["zh_tw"] = "留空則使用檔案名稱",
        },
        [FilesExist] = new()
        {
            ["ko"] = "저장할 위치에 이름이 같은 파일이 %1개 있습니다.\n\n둘 다 유지하면 새 파일 이름에 번호를 붙입니다.",
            ["ja"] = "保存先に同じ名前のファイルが%1個あります。\n\n両方残す場合、新しいファイル名に番号が付きます。",
            ["zh_cn"] = "保存位置已有 %1 个同名文件。\n\n如果两者都保留，新文件名会加上编号。",
            ["zh_tw"] = "儲存位置已有 %1 個同名檔案。\n\n如果兩者都保留，新檔名會加上編號。",
        },
        [NothingMatches] = new()
        {
            ["ko"] = "대상 확장자(%1)에 맞는 파일이 없습니다.\n\n필터 설정에서 확장자를 추가하거나 '모든 확장자 대상'을 선택하세요.",
            ["ja"] = "対象の拡張子（%1）に一致するファイルがありません。\n\nフィルター設定で拡張子を追加するか、すべての拡張子を対象にしてください。",
            ["zh_cn"] = "没有符合目标扩展名（%1）的文件。\n\n请在筛选设置中添加扩展名，或选择所有扩展名。",
            ["zh_tw"] = "沒有符合目標副檔名（%1）的檔案。\n\n請在篩選設定中新增副檔名，或選擇所有副檔名。",
        },
        [NoFiles] = new() { ["ko"] = "폴더에 파일이 없습니다.", ["ja"] = "フォルダーにファイルがありません。", ["zh_cn"] = "文件夹中没有文件。", ["zh_tw"] = "資料夾中沒有檔案。" },
        [InvalidName] = new() { ["ko"] = "파일 이름에 쓸 수 없는 글자", ["ja"] = "ファイル名に使えない文字", ["zh_cn"] = "包含文件名不允许的字符", ["zh_tw"] = "包含檔名不允許的字元" },
        [WillRename] = new() { ["ko"] = "%1개 항목의 이름을 바꿀 수 있습니다.", ["ja"] = "%1個の項目の名前を変更できます。", ["zh_cn"] = "可以重命名 %1 个项目。", ["zh_tw"] = "可以重新命名 %1 個項目。" },
        [NameConflicts] = new()
        {
            ["ko"] = "%1개 항목의 바뀔 이름에 문제가 있어 실행할 수 없습니다. 표에 빨간색으로 표시된 항목을 확인하고 옵션을 바꿔 주세요.",
            ["ja"] = "%1個の項目の新しい名前に問題があるため実行できません。表の赤い表示を確認し、オプションを変更してください。",
            ["zh_cn"] = "%1 个项目的新名称有问题，无法执行。请查看表中的红色标记并更改选项。",
            ["zh_tw"] = "%1 個項目的新名稱有問題，無法執行。請查看表中的紅色標記並變更選項。",
        },
        [NamedTwice] = new() { ["ko"] = "다른 항목과 이름이 겹침", ["ja"] = "他の項目と同じ名前", ["zh_cn"] = "与其他项目重名", ["zh_tw"] = "與其他項目同名" },
        [NameTaken] = new() { ["ko"] = "이미 있는 이름", ["ja"] = "既に存在する名前", ["zh_cn"] = "名称已存在", ["zh_tw"] = "名稱已存在" },
        [ExplorerMoves] = new()
        {
            ["ko"] = "이 폴더를 열어 둔 탐색기 창 %1개는 잠시 상위 폴더로 옮겼다가, 끝나면 다시 돌려놓습니다.",
            ["ja"] = "これらのフォルダーを開いているエクスプローラーのウィンドウ%1個は、一時的に上位フォルダーへ移動し、完了後に元へ戻します。",
            ["zh_cn"] = "有 %1 个资源管理器窗口正打开这些文件夹，它们会暂时转到上级文件夹，完成后再返回。",
            ["zh_tw"] = "有 %1 個檔案總管視窗正開啟這些資料夾，它們會暫時移到上層資料夾，完成後再返回。",
        },
        [MarkJoined] = new() { ["ko"] = "병합된 줄", ["ja"] = "結合した行", ["zh_cn"] = "已合并的行", ["zh_tw"] = "已合併的行" },
        [MarkRemoved] = new() { ["ko"] = "제거된 빈 줄", ["ja"] = "削除した空行", ["zh_cn"] = "已删除的空行", ["zh_tw"] = "已刪除的空行" },
        [MarkAdded] = new() { ["ko"] = "나눈 줄, 넣은 빈 줄", ["ja"] = "分割した行、挿入した空行", ["zh_cn"] = "已拆分的行、插入的空行", ["zh_tw"] = "已分割的行、插入的空行" },
        [Stopped] = new()
        {
            ["ko"] = "중단됨 — 파일 %2개 중 %1개 처리", ["ja"] = "中断しました — %2個中%1個のファイルを処理", ["zh_cn"] = "已停止 — 已处理 %2 个文件中的 %1 个", ["zh_tw"] = "已停止 — 已處理 %2 個檔案中的 %1 個",
        },
        [KeepBoth] = new() { ["ko"] = "둘 다 유지", ["ja"] = "両方残す", ["zh_cn"] = "两者都保留", ["zh_tw"] = "兩者都保留" },
        [Overwrite] = new() { ["ko"] = "덮어쓰기", ["ja"] = "上書き", ["zh_cn"] = "覆盖", ["zh_tw"] = "覆寫" },
        [LostCharacters] = new()
        {
            ["ko"] = "%1개 파일에 %2 인코딩으로 저장할 수 없는 글자가 있어 ?로 바꿨습니다.",
            ["ja"] = "%1個のファイルに%2で保存できない文字があり、?に置き換えました。",
            ["zh_cn"] = "%1 个文件含有 %2 无法保存的字符，已替换为 ?。",
            ["zh_tw"] = "%1 個檔案含有 %2 無法儲存的字元，已取代為 ?。",
        },
    };

    public const string FolderUse = "The default folder for results. A folder set in a tab of its own does not change.";
    public const string BadFolder = "This folder cannot be used. The current folder is still %1.";
    public const string KeyRule = "Use a combination with Ctrl or Alt, or one of the keys F1–F24. Choosing the shortcut of another tab swaps the two.";
    public const string LicenseText = "License text";
    public const string BlankTitle = "Blank = use the file name";
    public const string FilesExist = "%1 file(s) with the same name already exist in the save location.\n\nIf you keep both, the new file names get a number.";
    public const string NothingMatches = "No files match the extensions (%1).\n\nAdd the extension in the filter settings or select All Extensions.";
    public const string NoFiles = "There are no files in the folder.";
    public const string InvalidName = "Characters not allowed in file names";
    public const string WillRename = "%1 item(s) can be renamed.";
    public const string NameConflicts = "%1 new name(s) are not possible, so nothing can be renamed yet. Check the items marked red in the table and change the options.";
    public const string NamedTwice = "Same name as another item";
    public const string NameTaken = "Name already exists";
    public const string ExplorerMoves = "%1 Explorer window(s) showing these folders will go to the parent folder for a moment and return afterwards.";
    public const string MarkJoined = "Merged lines";
    public const string MarkRemoved = "Blank lines removed";
    public const string MarkAdded = "Lines split, blank lines added";
    public const string Stopped = "Stopped — %1 of %2 file(s) processed";
    public const string KeepBoth = "Keep Both";
    public const string Overwrite = "Overwrite";
    public const string LostCharacters = "%1 file(s) contained characters that %2 cannot store. They were replaced with ?.";
}
