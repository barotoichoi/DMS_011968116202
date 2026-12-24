using System.Globalization;

static class RecoveryTime
{
    const string ServerFormat = "yyyy-MM-dd HH:mm:ss.ffffffzz";
    const string LocalFormat = "dd/MM/yyyy HH:mm:ss";
    static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
    static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    // Bỏ phần lẻ khi hiển thị và chọn mốc. Binlog vẫn giữ nguyên thời gian COMMIT.
    static DateTimeOffset Local(string utc)
    {
        var instant = DateTimeOffset.ParseExact(utc, ServerFormat, Culture);
        return instant.AddTicks(-(instant.Ticks % TimeSpan.TicksPerSecond)).ToOffset(Vietnam);
    }

    public static string WholeSecondUtc(string utc) =>
        Local(utc).ToUniversalTime().ToString(ServerFormat, Culture);

    public static string Display(string utc) => Local(utc).ToString(LocalFormat, Culture);

    // Khoảng này bảo đảm giữ giao dịch B và loại giao dịch C trong bài demo.
    public static string Choose(string valid, string beforeError, string suggested, CancellationToken token)
    {
        var start = Local(valid);
        var end = Local(beforeError);
        if (!(start < Local(suggested) && Local(suggested) < end))
            throw new InvalidOperationException("Đồng hồ máy chủ bất thường. Hãy chạy lại demo.");

        Console.WriteLine("\nCHỌN MỐC PHỤC HỒI TRƯỚC BƯỚC 6 • GIỜ VIỆT NAM (UTC+7)");
        Console.WriteLine($"Chọn sau  {Display(valid)}  (đã lưu email đúng)");
        Console.WriteLine($"và trước  {Display(beforeError)}  (sắp ghi email sai).");
        Console.WriteLine($"Enter để dùng mốc gợi ý {Display(suggested)}.");
        Console.WriteLine(start.Date == end.Date
            ? "Hoặc nhập giờ theo dạng HH:mm:ss."
            : "Hai mốc khác ngày. Nhập ngày và giờ theo dạng dd/MM/yyyy HH:mm:ss.");
        while (true)
        {
            token.ThrowIfCancellationRequested();
            Console.Write("Mốc bạn chọn (Q để dừng): ");
            string? input = Console.ReadLine()?.Trim();
            token.ThrowIfCancellationRequested();
            if (input == null || input.Equals("q", StringComparison.OrdinalIgnoreCase))
                throw new OperationCanceledException("Đã dừng trước bước phục hồi.");
            if (input.Length == 0) return suggested;
            if (!input.Contains(' ') && start.Date == end.Date)
                input = start.ToString("dd/MM/yyyy ", Culture) + input;
            if (DateTime.TryParseExact(input, LocalFormat,
                    Culture, DateTimeStyles.None, out var wallTime))
            {
                var chosen = new DateTimeOffset(wallTime, Vietnam);
                if (start < chosen && chosen < end)
                    return chosen.ToUniversalTime().ToString(ServerFormat, Culture);
            }
            Console.WriteLine("Sai định dạng hoặc nằm ngoài khoảng trên. Hãy chọn lại một mốc ở giữa hai thời điểm.");
        }
    }
}
