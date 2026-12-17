using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Controls;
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

    /// <summary>Without the slashes that v1.x puts before headings.</summary>
    public static string Title(string text) => text.TrimStart('/', ' ');

    /// <summary>Without the details in brackets or after a dash.</summary>
    public static string Short(string text) => Details().Replace(text, "");

    /// <summary>Labels an option with the main part of its name. The details after it go into the tooltip.</summary>
    public static void Label(ContentControl option, string text)
    {
        var label = Short(text);
        option.Content = label;
        option.ToolTip = label == text ? null : text;
    }

    [GeneratedRegex(@"\s*([(（]| [—–-] ).*$")] private static partial Regex Details();
    [GeneratedRegex(@"%\d")] private static partial Regex Placeholder();
    [GeneratedRegex(@"^[\p{So}\p{Cs}\uFE0F\s]+")] private static partial Regex LeadingSymbols();

    /// <summary>Text that did not exist in v1.x.</summary>
    private static readonly Dictionary<string, Dictionary<string, string>> Added = new()
    {
        [Next] = new() { ["ko"] = "이어서 작업", ["ja"] = "続けて作業", ["zh_cn"] = "继续处理", ["zh_tw"] = "繼續處理" },
        [NextMeans] = new() { ["ko"] = "결과 파일을 다른 기능에서 엽니다", ["ja"] = "結果ファイルを別の機能で開きます", ["zh_cn"] = "在其他功能中打开结果文件", ["zh_tw"] = "在其他功能中開啟結果檔案" },
        [FolderUse] = new()
        {
            ["ko"] = "결과를 저장할 기본 폴더입니다. 기능마다 따로 정한 폴더는 바뀌지 않습니다.",
            ["ja"] = "結果を保存する既定のフォルダです。各機能で個別に指定したフォルダは変わりません。",
            ["zh_cn"] = "保存结果的默认文件夹。各功能中单独指定的文件夹不会改变。",
            ["zh_tw"] = "儲存結果的預設資料夾。各功能中單獨指定的資料夾不會改變。",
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
            ["ko"] = "Ctrl 또는 Alt와 함께 누르거나 F1~F24 키를 쓸 수 있습니다. 다른 기능에서 쓰는 단축키를 고르면 서로 맞바꿉니다.",
            ["ja"] = "CtrlまたはAltとの組み合わせ、もしくはF1～F24キーを使用できます。他の機能のショートカットを選ぶと、互いに入れ替わります。",
            ["zh_cn"] = "可使用与 Ctrl 或 Alt 的组合键，或 F1～F24 键。如果选择其他功能的快捷键，两者会互换。",
            ["zh_tw"] = "可使用與 Ctrl 或 Alt 的組合鍵，或 F1～F24 鍵。如果選擇其他功能的快速鍵，兩者會互換。",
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
        [NameConflicts] = new() { ["ko"] = "%1개 항목의 바뀔 이름에 문제가 있습니다", ["ja"] = "%1個の項目の新しい名前に問題があります", ["zh_cn"] = "%1 个项目的新名称有问题", ["zh_tw"] = "%1 個項目的新名稱有問題" },
        [NewName] = new() { ["ko"] = "바뀔 이름", ["ja"] = "変更後の名前", ["zh_cn"] = "新名称", ["zh_tw"] = "新名稱" },
        [NamesAppear] = new() { ["ko"] = "바뀔 이름이 바로 나타납니다", ["ja"] = "新しい名前がすぐに表示されます", ["zh_cn"] = "新名称会立即显示", ["zh_tw"] = "新名稱會立即顯示" },
        [AddFilesFirst] = new() { ["ko"] = "파일을 추가하면 바뀔 이름이 나타납니다.", ["ja"] = "ファイルを追加すると新しい名前が表示されます。", ["zh_cn"] = "添加文件后会显示新名称。", ["zh_tw"] = "新增檔案後會顯示新名稱。" },
        [AddFolderFirst] = new() { ["ko"] = "폴더를 추가하면 바뀔 이름이 나타납니다.", ["ja"] = "フォルダーを追加すると新しい名前が表示されます。", ["zh_cn"] = "添加文件夹后会显示新名称。", ["zh_tw"] = "新增資料夾後會顯示新名稱。" },
        [SomeSkipped] = new() { ["ko"] = "%1개 건너뜀 · 이유는 목록에 나옵니다", ["ja"] = "%1個スキップ · 理由はリストに表示されます", ["zh_cn"] = "跳过 %1 个 · 原因见列表", ["zh_tw"] = "略過 %1 個 · 原因見清單" },
        [UndoNames] = new() { ["ko"] = "이름을 원래대로 되돌립니다", ["ja"] = "元の名前に戻します", ["zh_cn"] = "恢复原来的名称", ["zh_tw"] = "還原為原來的名稱" },
        [FilesToAdd] = new() { ["ko"] = "추가할 파일", ["ja"] = "追加するファイル", ["zh_cn"] = "要添加的文件", ["zh_tw"] = "要新增的檔案" },
        [Example] = new() { ["ko"] = "예시", ["ja"] = "例", ["zh_cn"] = "示例", ["zh_tw"] = "範例" },
        [Method] = new() { ["ko"] = "변환 방식", ["ja"] = "変換方式", ["zh_cn"] = "方式", ["zh_tw"] = "方式" },
        [Digits] = new() { ["ko"] = "%1자리", ["ja"] = "%1桁", ["zh_cn"] = "%1 位", ["zh_tw"] = "%1 位" },
        [SolveConflicts] = new() { ["ko"] = "목록에 빨간색으로 표시된 항목을 확인하고 옵션을 바꿔 주세요.", ["ja"] = "リストの赤い項目を確認し、オプションを変更してください。", ["zh_cn"] = "请查看列表中标红的项目并更改选项。", ["zh_tw"] = "請查看清單中標紅的項目並變更選項。" },
        [StoppedEarly] = new() { ["ko"] = "중간에 중단했습니다", ["ja"] = "途中で中断しました", ["zh_cn"] = "已中途停止", ["zh_tw"] = "已中途停止" },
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
        [GroupContents] = new() { ["ko"] = "파일 내용", ["ja"] = "ファイルの内容", ["zh_cn"] = "文件内容", ["zh_tw"] = "檔案內容" },
        [GroupNames] = new() { ["ko"] = "파일 이름", ["ja"] = "ファイル名", ["zh_cn"] = "文件名", ["zh_tw"] = "檔案名稱" },
        [MenuSize] = new() { ["ko"] = "메뉴 이름 보이기·숨기기", ["ja"] = "メニュー名の表示・非表示", ["zh_cn"] = "显示或隐藏菜单名称", ["zh_tw"] = "顯示或隱藏選單名稱" },
        [MinimizeWindow] = new() { ["ko"] = "최소화", ["ja"] = "最小化", ["zh_cn"] = "最小化", ["zh_tw"] = "最小化" },
        [MaximizeWindow] = new() { ["ko"] = "최대화", ["ja"] = "最大化", ["zh_cn"] = "最大化", ["zh_tw"] = "最大化" },
        [RestoreWindow] = new() { ["ko"] = "이전 크기로", ["ja"] = "元に戻す", ["zh_cn"] = "还原", ["zh_tw"] = "還原" },
        [CloseWindow] = new() { ["ko"] = "닫기", ["ja"] = "閉じる", ["zh_cn"] = "关闭", ["zh_tw"] = "關閉" },
        [Custom] = new() { ["ko"] = "직접 설정", ["ja"] = "カスタム", ["zh_cn"] = "自定义", ["zh_tw"] = "自訂" },
        [Change] = new() { ["ko"] = "변경", ["ja"] = "変更", ["zh_cn"] = "更改", ["zh_tw"] = "變更" },
        [Status] = new() { ["ko"] = "상태", ["ja"] = "状態", ["zh_cn"] = "状态", ["zh_tw"] = "狀態" },
        [Waiting] = new() { ["ko"] = "대기", ["ja"] = "待機", ["zh_cn"] = "等待", ["zh_tw"] = "等待" },
        [Finished] = new() { ["ko"] = "완료", ["ja"] = "完了", ["zh_cn"] = "完成", ["zh_tw"] = "完成" },
        [CharactersLost] = new() { ["ko"] = "글자 %1개 손상", ["ja"] = "%1文字破損", ["zh_cn"] = "%1 个字符损坏", ["zh_tw"] = "%1 個字元損壞" },
        [WithDamage] = new() { ["ko"] = "손상 글자 있음", ["ja"] = "破損文字あり", ["zh_cn"] = "含损坏字符", ["zh_tw"] = "含損壞字元" },
        [NotDone] = new() { ["ko"] = "실패", ["ja"] = "失敗", ["zh_cn"] = "失败", ["zh_tw"] = "失敗" },
        [ReadyToStart] = new() { ["ko"] = "파일 %1개를 교정할 준비가 됐습니다", ["ja"] = "%1個のファイルを修正できます", ["zh_cn"] = "可以校正 %1 个文件", ["zh_tw"] = "可以校正 %1 個檔案" },
        [Encoding] = new() { ["ko"] = "인코딩", ["ja"] = "エンコード", ["zh_cn"] = "编码", ["zh_tw"] = "編碼" },
        [Options] = new() { ["ko"] = "옵션", ["ja"] = "オプション", ["zh_cn"] = "选项", ["zh_tw"] = "選項" },
        [Stop] = new() { ["ko"] = "중단", ["ja"] = "中断", ["zh_cn"] = "停止", ["zh_tw"] = "停止" },
        [SaveFolder] = new() { ["ko"] = "저장 위치", ["ja"] = "保存先", ["zh_cn"] = "保存位置", ["zh_tw"] = "儲存位置" },
        [ChooseWhenSaving] = new() { ["ko"] = "저장할 때 선택", ["ja"] = "保存時に選択", ["zh_cn"] = "保存时选择", ["zh_tw"] = "儲存時選擇" },
        [Recommended] = new() { ["ko"] = "%1 · 추천", ["ja"] = "%1 · おすすめ", ["zh_cn"] = "%1 · 推荐", ["zh_tw"] = "%1 · 建議" },
        [Detected] = new() { ["ko"] = "%1 인코딩으로 감지, 신뢰도 %2", ["ja"] = "%1 と判定、信頼度 %2", ["zh_cn"] = "检测为 %1，可信度 %2", ["zh_tw"] = "偵測為 %1，可信度 %2" },
        [NothingToMerge] = new() { ["ko"] = "파일을 추가하고 병합을 시작하세요.", ["ja"] = "ファイルを追加して結合を開始してください。", ["zh_cn"] = "请添加文件后开始合并。", ["zh_tw"] = "請新增檔案後開始合併。" },
        [ReadyToMerge] = new() { ["ko"] = "파일 %1개를 병합할 준비가 됐습니다", ["ja"] = "%1個のファイルを結合できます", ["zh_cn"] = "可以合并 %1 个文件", ["zh_tw"] = "可以合併 %1 個檔案" },
        [LinesInOrder] = new() { ["ko"] = "총 %1줄 · 목록 순서대로 병합합니다", ["ja"] = "合計%1行 · リストの順に結合します", ["zh_cn"] = "共 %1 行 · 按列表顺序合并", ["zh_tw"] = "共 %1 行 · 依清單順序合併" },
        [Saving] = new() { ["ko"] = "저장 중…", ["ja"] = "保存中…", ["zh_cn"] = "正在保存…", ["zh_tw"] = "正在儲存…" },
        [UndoMeans] = new() { ["ko"] = "방금 만든 파일을 휴지통으로 보냅니다", ["ja"] = "作成したファイルをごみ箱に移動します", ["zh_cn"] = "将刚创建的文件移到回收站", ["zh_tw"] = "將剛建立的檔案移到資源回收筒" },
        [Direction] = new() { ["ko"] = "변환 방향", ["ja"] = "変換方向", ["zh_cn"] = "转换方向", ["zh_tw"] = "轉換方向" },
        [ReadyToConvert] = new() { ["ko"] = "파일 %1개를 변환할 준비가 됐습니다", ["ja"] = "%1個のファイルを変換できます", ["zh_cn"] = "可以转换 %1 个文件", ["zh_tw"] = "可以轉換 %1 個檔案" },
        [Replaced] = new() { ["ko"] = "일부 글자 대체", ["ja"] = "一部の文字を置換", ["zh_cn"] = "部分字符已替换", ["zh_tw"] = "部分字元已取代" },
        [WithReplaced] = new() { ["ko"] = "대체된 글자 있음", ["ja"] = "置換文字あり", ["zh_cn"] = "含替换字符", ["zh_tw"] = "含取代字元" },
        [MarkedChanges] = new() { ["ko"] = "변경 %1곳", ["ja"] = "変更 %1か所", ["zh_cn"] = "%1 处更改", ["zh_tw"] = "%1 處變更" },
        [ChangeAt] = new() { ["ko"] = "변경 %1 / %2", ["ja"] = "変更 %1 / %2", ["zh_cn"] = "更改 %1 / %2", ["zh_tw"] = "變更 %1 / %2" },
        [LineCount] = new() { ["ko"] = "%1줄", ["ja"] = "%1行", ["zh_cn"] = "%1 行", ["zh_tw"] = "%1 行" },
        [PasteOrDrop] = new() { ["ko"] = "여기에 텍스트를 붙여넣거나 TXT 파일을 끌어다 놓으세요.", ["ja"] = "ここにテキストを貼り付けるか、TXTファイルをドロップしてください。", ["zh_cn"] = "在此粘贴文本，或拖入 TXT 文件。", ["zh_tw"] = "在此貼上文字，或拖入 TXT 檔案。" },
        [NothingToFix] = new() { ["ko"] = "텍스트를 붙여넣거나 파일을 여세요.", ["ja"] = "テキストを貼り付けるか、ファイルを開いてください。", ["zh_cn"] = "请粘贴文本或打开文件。", ["zh_tw"] = "請貼上文字或開啟檔案。" },
        [TextReady] = new() { ["ko"] = "교정할 준비가 됐습니다", ["ja"] = "修正できます", ["zh_cn"] = "可以校正", ["zh_tw"] = "可以校正" },
        [Outdated] = new() { ["ko"] = "원본이나 옵션이 바뀌었습니다", ["ja"] = "テキストまたはオプションが変更されました", ["zh_cn"] = "文本或选项已更改", ["zh_tw"] = "文字或選項已變更" },
        [FixAgain] = new() { ["ko"] = "다시 교정하면 교정본에 반영됩니다.", ["ja"] = "もう一度修正すると結果に反映されます。", ["zh_cn"] = "再次校正即可更新结果。", ["zh_tw"] = "再次校正即可更新結果。" },
        [NothingWrong] = new() { ["ko"] = "고칠 곳이 없습니다", ["ja"] = "修正する箇所はありません", ["zh_cn"] = "没有需要更改的地方", ["zh_tw"] = "沒有需要更改的地方" },
        [LinesBecame] = new() { ["ko"] = "%1줄 → %2줄", ["ja"] = "%1行 → %2行", ["zh_cn"] = "%1 行 → %2 行", ["zh_tw"] = "%1 行 → %2 行" },
        [UndoFix] = new() { ["ko"] = "원본을 교정 전으로 되돌리고 교정본을 지웁니다", ["ja"] = "元のテキストを修正前に戻し、結果を消去します", ["zh_cn"] = "将原文恢复到校正前并清除结果", ["zh_tw"] = "將原文還原到校正前並清除結果" },
        [Cover] = new() { ["ko"] = "표지 이미지", ["ja"] = "表紙画像", ["zh_cn"] = "封面图片", ["zh_tw"] = "封面圖片" },
        [NoCover] = new() { ["ko"] = "비워두면 표지 없음", ["ja"] = "空欄の場合は表紙なし", ["zh_cn"] = "留空则无封面", ["zh_tw"] = "留空則無封面" },
        [BadCover] = new() { ["ko"] = "이 이미지는 표지로 쓸 수 없습니다. JPG, PNG, GIF 파일을 골라 주세요.", ["ja"] = "この画像は表紙に使用できません。JPG、PNG、GIFファイルを選択してください。", ["zh_cn"] = "此图片无法用作封面。请选择 JPG、PNG 或 GIF 文件。", ["zh_tw"] = "此圖片無法用作封面。請選擇 JPG、PNG 或 GIF 檔案。" },
        [ImagesToo] = new() { ["ko"] = "이미지도 저장", ["ja"] = "画像も保存", ["zh_cn"] = "同时保存图片", ["zh_tw"] = "同時儲存圖片" },
        [ImagesWhere] = new() { ["ko"] = "텍스트 옆에 '파일명_images' 폴더를 만들어 저장합니다", ["ja"] = "テキストの隣に「ファイル名_images」フォルダーを作成して保存します", ["zh_cn"] = "保存到文本旁边的“文件名_images”文件夹中", ["zh_tw"] = "儲存到文字檔旁邊的「檔名_images」資料夾中" },
        [FolderGone] = new() { ["ko"] = "이 폴더를 찾을 수 없습니다.", ["ja"] = "このフォルダーが見つかりません。", ["zh_cn"] = "找不到此文件夹。", ["zh_tw"] = "找不到此資料夾。" },
        [FolderAsk] = new() { ["ko"] = "저장할 폴더를 찾을 수 없습니다:\n%1\n\n다른 폴더를 고르거나 이 폴더를 다시 만들 수 있습니다.", ["ja"] = "保存先のフォルダーが見つかりません:\n%1\n\n別のフォルダーを選ぶか、このフォルダーを作成し直してください。", ["zh_cn"] = "找不到保存文件夹：\n%1\n\n请选择其他文件夹，或重新创建此文件夹。", ["zh_tw"] = "找不到儲存資料夾：\n%1\n\n請選擇其他資料夾，或重新建立此資料夾。" },
        [ChooseFolder] = new() { ["ko"] = "폴더 선택", ["ja"] = "フォルダーを選択", ["zh_cn"] = "选择文件夹", ["zh_tw"] = "選擇資料夾" },
        [CreateFolder] = new() { ["ko"] = "다시 만들기", ["ja"] = "作成し直す", ["zh_cn"] = "重新创建", ["zh_tw"] = "重新建立" },
        [NotCreated] = new() { ["ko"] = "폴더를 만들 수 없습니다. 드라이브가 연결되어 있는지 확인해 주세요.\n%1", ["ja"] = "フォルダーを作成できません。ドライブが接続されているか確認してください。\n%1", ["zh_cn"] = "无法创建文件夹。请检查驱动器是否已连接。\n%1", ["zh_tw"] = "無法建立資料夾。請檢查磁碟機是否已連接。\n%1" },
        [TrayTitle] = new() { ["ko"] = "창 닫기", ["ja"] = "ウィンドウを閉じる", ["zh_cn"] = "关闭窗口", ["zh_tw"] = "關閉視窗" },
        [TrayKeep] = new() { ["ko"] = "창을 닫아도 트레이에서 계속 실행", ["ja"] = "ウィンドウを閉じてもトレイで実行を続ける", ["zh_cn"] = "关闭窗口后在托盘中继续运行", ["zh_tw"] = "關閉視窗後在系統匣中繼續執行" },
        [TrayNote] = new() { ["ko"] = "진행 중인 작업이 계속되고, 끝나면 알려드립니다. 트레이 아이콘을 클릭하면 창이 다시 열리고, 우클릭하면 종료할 수 있습니다.", ["ja"] = "処理は続行され、完了すると通知されます。トレイアイコンをクリックするとウィンドウが再び開き、右クリックで終了できます。", ["zh_cn"] = "正在进行的任务会继续，完成后会通知您。单击托盘图标可重新打开窗口，右键单击可退出。", ["zh_tw"] = "進行中的工作會繼續，完成後會通知您。按一下系統匣圖示可重新開啟視窗，按右鍵可結束程式。" },
        [TrayStays] = new() { ["ko"] = "트레이에서 계속 실행 중입니다. 종료하려면 아이콘을 우클릭하세요.", ["ja"] = "トレイで実行中です。終了するにはアイコンを右クリックしてください。", ["zh_cn"] = "仍在托盘中运行。右键单击图标可退出。", ["zh_tw"] = "仍在系統匣中執行。以右鍵按一下圖示可結束程式。" },
        [TrayOpen] = new() { ["ko"] = "File Nexus Suite 열기", ["ja"] = "File Nexus Suite を開く", ["zh_cn"] = "打开 File Nexus Suite", ["zh_tw"] = "開啟 File Nexus Suite" },
        [ImagesSaved] = new() { ["ko"] = "이미지", ["ja"] = "画像", ["zh_cn"] = "图片", ["zh_tw"] = "圖片" },
    };

    public const string Cover = "Cover image";
    public const string NoCover = "Blank = no cover";
    public const string BadCover = "This image cannot be used as a cover. Choose a JPG, PNG or GIF file.";
    public const string ImagesToo = "Save images too";
    public const string ImagesWhere = "In a folder next to the text, named after it with “_images”";
    public const string FolderGone = "This folder cannot be found.";
    public const string FolderAsk = "The folder for saving cannot be found:\n%1\n\nChoose another folder, or create this one again.";
    public const string ChooseFolder = "Choose Folder";
    public const string CreateFolder = "Create Again";
    public const string NotCreated = "The folder could not be created. Its drive may not be connected.\n%1";
    public const string TrayTitle = "Closing the window";
    public const string TrayKeep = "Keep running in the tray when the window is closed";
    public const string TrayNote = "Work in progress goes on, and you are told when it is done. Click the tray icon to open the window again, or right-click it to quit.";
    public const string TrayStays = "Still running here. Right-click the icon to quit.";
    public const string TrayOpen = "Open File Nexus Suite";
    public const string ImagesSaved = "Images";
    public const string MarkedChanges = "%1 changes";
    public const string ChangeAt = "Change %1 / %2";
    public const string LineCount = "%1 lines";
    public const string PasteOrDrop = "Paste a text here, or drop a TXT file.";
    public const string NothingToFix = "Paste a text or open a file.";
    public const string TextReady = "Ready to fix";
    public const string Outdated = "The text or the options have changed";
    public const string FixAgain = "Fix it again to update the result.";
    public const string NothingWrong = "Nothing had to be changed";
    public const string LinesBecame = "%1 → %2 lines";
    public const string UndoFix = "Takes the original back to how it was and removes the result";
    public const string GroupContents = "File contents";
    public const string GroupNames = "File names";
    public const string MenuSize = "Show or hide menu names";
    public const string MinimizeWindow = "Minimize";
    public const string MaximizeWindow = "Maximize";
    public const string RestoreWindow = "Restore";
    public const string CloseWindow = "Close";
    public const string Custom = "Custom";
    public const string Change = "Change";
    public const string Status = "Status";
    public const string Waiting = "Waiting";
    public const string Finished = "Done";
    public const string CharactersLost = "%1 damaged";
    public const string WithDamage = "With damaged characters";
    public const string NotDone = "Failed";
    public const string ReadyToStart = "%1 file(s) ready to fix";
    public const string Encoding = "Encoding";
    public const string Options = "Options";
    public const string Stop = "Stop";
    public const string SaveFolder = "Save to";
    public const string ChooseWhenSaving = "Choose when saving";
    public const string Recommended = "%1 · recommended";
    public const string Detected = "Detected as %1, confidence %2";
    public const string NothingToMerge = "Add files and start merging.";
    public const string ReadyToMerge = "%1 file(s) ready to merge";
    public const string LinesInOrder = "%1 lines in total, merged in the order of the list";
    public const string Saving = "Saving…";
    public const string UndoMeans = "Moves the files that were just created to the recycle bin";
    public const string Direction = "Conversion";
    public const string ReadyToConvert = "%1 file(s) ready to convert";
    public const string Replaced = "Characters replaced";
    public const string WithReplaced = "With replaced characters";
    public const string FolderUse = "The default folder for results. A folder set in a function itself does not change.";
    public const string BadFolder = "This folder cannot be used. The current folder is still %1.";
    public const string KeyRule = "Use a combination with Ctrl or Alt, or one of the keys F1–F24. Choosing the shortcut of another function swaps the two.";
    public const string LicenseText = "License text";
    public const string BlankTitle = "Blank = use the file name";
    public const string FilesExist = "%1 file(s) with the same name already exist in the save location.\n\nIf you keep both, the new file names get a number.";
    public const string NothingMatches = "No files match the extensions (%1).\n\nAdd the extension in the filter settings or select All Extensions.";
    public const string NoFiles = "There are no files in the folder.";
    public const string InvalidName = "Characters not allowed in file names";
    public const string WillRename = "%1 item(s) can be renamed.";
    public const string NameConflicts = "The new names of %1 item(s) are not possible";
    public const string NewName = "New name";
    public const string NamesAppear = "The new names appear right away";
    public const string AddFilesFirst = "Add files to see their new names.";
    public const string AddFolderFirst = "Add a folder to see the new names.";
    public const string SomeSkipped = "%1 skipped, with the reason in the list";
    public const string UndoNames = "Gives everything its old name back";
    public const string FilesToAdd = "Files to add";
    public const string Example = "Example";
    public const string Method = "Method";
    public const string Digits = "%1 digits";
    public const string SolveConflicts = "Check the items marked red in the list and change the options.";
    public const string StoppedEarly = "Stopped before the end";
    public const string NamedTwice = "Same name as another item";
    public const string NameTaken = "Name already exists";
    public const string ExplorerMoves = "%1 Explorer window(s) showing these folders will go to the parent folder for a moment and return afterwards.";
    public const string MarkJoined = "Merged lines";
    public const string MarkRemoved = "Blank lines removed";
    public const string MarkAdded = "Lines split, blank lines added";
    public const string Stopped = "Stopped — %1 of %2 file(s) processed";
    public const string Next = "Continue with…";
    public const string NextMeans = "Opens the result in another function";
    public const string KeepBoth = "Keep Both";
    public const string Overwrite = "Overwrite";
    public const string LostCharacters = "%1 file(s) contained characters that %2 cannot store. They were replaced with ?.";
}
