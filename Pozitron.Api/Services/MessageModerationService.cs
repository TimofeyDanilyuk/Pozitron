using System.Text;
using System.Text.RegularExpressions;

namespace Pozitron.Api.Services;

/// <summary>
/// Базовый сервис автоматического определения нежелательных сообщений в реальном времени.
/// Выполняет нормализацию текста и расчёт скоринговой оценки риска (подготовлен к замене/дополнению ONNX-моделью).
/// </summary>
public partial class MessageModerationService : IMessageModerationService
{
    private const double Threshold = 0.65;

    private static readonly Dictionary<char, char> Homoglyphs = new()
    {
        ['a'] = 'а', ['e'] = 'е', ['o'] = 'о', ['p'] = 'р',
        ['c'] = 'с', ['x'] = 'х', ['y'] = 'у', ['k'] = 'к',
        ['m'] = 'м', ['h'] = 'н', ['t'] = 'т', ['b'] = 'в',
        ['0'] = 'о', ['3'] = 'з', ['@'] = 'а'
    };

    private static readonly string[] SpamPatterns =
    {
        "быстрый заработок", "казино", "криптосигнал", "переходи по ссылке",
        "бесплатные деньги", "выиграл приз", "срочно переведи", "легкий доход"
    };

    private static readonly string[] ToxicPatterns =
    {
        "идиот", "дурак", "тупой", "ненавижу всех", "заткнись"
    };

    public Task<ModerationResult> EvaluateAsync(string content, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(content))
            return Task.FromResult(new ModerationResult(false, 0.0, "clean", string.Empty));

        var normalized = NormalizeText(content);
        double score = 0.0;
        string category = "clean";
        var reasons = new List<string>();

        if (SpamPatterns.Any(p => normalized.Contains(p, StringComparison.Ordinal)))
        {
            score += 0.75;
            category = "spam";
            reasons.Add("обнаружены признаки спама или фишинга");
        }

        if (ToxicPatterns.Any(p => normalized.Contains(p, StringComparison.Ordinal)))
        {
            score += 0.70;
            category = category == "clean" ? "toxic" : category;
            reasons.Add("обнаружена нежелательная или токсичная лексика");
        }

        if (UrlRegex().Matches(content).Count >= 3)
        {
            score += 0.45;
            if (category == "clean") category = "spam";
            reasons.Add("избыточное количество внешних ссылок");
        }

        var letters = content.Where(char.IsLetter).ToList();
        if (letters.Count >= 12)
        {
            double upperRatio = (double)letters.Count(char.IsUpper) / letters.Count;
            if (upperRatio >= 0.85)
            {
                score += 0.25;
                reasons.Add("чрезмерное использование заглавных букв");
            }
        }

        score = Math.Min(1.0, Math.Round(score, 2));
        bool isUnwanted = score >= Threshold;
        string reason = isUnwanted
            ? string.Join("; ", reasons)
            : string.Empty;

        return Task.FromResult(new ModerationResult(isUnwanted, score, category, reason));
    }

    private static string NormalizeText(string input)
    {
        var lower = input.ToLowerInvariant();
        var sb = new StringBuilder(lower.Length);
        char prev = '\0';

        foreach (var ch in lower)
        {
            var mapped = Homoglyphs.TryGetValue(ch, out var ru) ? ru : ch;
            if (mapped == prev && char.IsLetter(mapped))
                continue;
            sb.Append(mapped);
            prev = mapped;
        }

        return MultiSpaceRegex().Replace(sb.ToString(), " ").Trim();
    }

    [GeneratedRegex(@"https?://\S+", RegexOptions.IgnoreCase)]
    private static partial Regex UrlRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();
}
