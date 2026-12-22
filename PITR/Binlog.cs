using System.Globalization;
using System.Text.RegularExpressions;

record Commit(string Utc, long End);

static class Binlog
{
    // Chỉ đọc bản DECODE-ROWS để tìm ranh giới COMMIT; bản phát lại giữ nguyên sự kiện nhị phân.
    public static List<Commit> ReadCommits(string path)
    {
        List<Commit> result = [];
        string? utc = null;
        foreach (string line in File.ReadLines(path)) {
            Match stamp = Regex.Match(line, @"^# original_commit_timestamp=(\d+)");
            if (stamp.Success) {
                long micros = long.Parse(stamp.Groups[1].Value, CultureInfo.InvariantCulture);
                utc = DateTimeOffset.UnixEpoch.AddTicks(checked(micros*10))
                    .ToString("yyyy-MM-dd HH:mm:ss.ffffffzz", CultureInfo.InvariantCulture);
            }
            Match xid = Regex.Match(line, @"^#.*\bend_log_pos\s+(\d+).*\bXid\s*=");
            if (!xid.Success) continue;
            if (utc == null) throw new Exception("Thiếu thời gian COMMIT trong binlog MySQL 8.");
            result.Add(new(utc, long.Parse(xid.Groups[1].Value, CultureInfo.InvariantCulture)));
            utc = null;
        }
        return result;
    }

    public static BinPoint StopAt(BinPoint start, List<Commit> transactions, string targetUtc)
    {
        // UTC luôn cùng định dạng với 6 chữ số thập phân. Không cắt ngang giao dịch.
        var last = transactions.LastOrDefault(tx => string.CompareOrdinal(tx.Utc,targetUtc) <= 0);
        return last == null ? start : new BinPoint(start.File,last.End);
    }
}
