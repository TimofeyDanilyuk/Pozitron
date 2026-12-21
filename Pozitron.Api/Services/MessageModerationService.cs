using System.Text;
using System.Text.RegularExpressions;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Pozitron.Api.Services;

// Проверка нежелательных сообщений: нормализация (омоглифы, повторы) и ONNX-инференс с резервным эвристическим скорингом.
public partial class MessageModerationService : IMessageModerationService, IDisposable
{
    private readonly InferenceSession? _session;
    private readonly ILogger<MessageModerationService> _logger;
    private readonly string _inputName;
    private readonly string _probOutputName;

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

    public MessageModerationService(ILogger<MessageModerationService> logger, IWebHostEnvironment env)
    {
        _logger = logger;
        _inputName = "input";
        _probOutputName = "probabilities";

        var modelPath = Path.Combine(env.ContentRootPath, "Models", "moderation_model.onnx");
        if (!File.Exists(modelPath))
        {
            modelPath = Path.Combine(AppContext.BaseDirectory, "Models", "moderation_model.onnx");
        }

        if (File.Exists(modelPath))
        {
            try
            {
                _session = new InferenceSession(modelPath);
                _inputName = _session.InputMetadata.Keys.FirstOrDefault() ?? "input";
                _probOutputName = _session.OutputMetadata.Keys.FirstOrDefault(k => k.Contains("prob", StringComparison.OrdinalIgnoreCase))
                    ?? _session.OutputMetadata.Keys.LastOrDefault()
                    ?? "probabilities";
                _logger.LogInformation("ONNX-модель модерации загружена: {Path}", modelPath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось загрузить ONNX-модель модерации, включён резервный режим.");
            }
        }
        else
        {
            _logger.LogWarning("Файл ONNX-модели не найден ({Path}), используется резервный эвристический режим.", modelPath);
        }
    }

    public Task<ModerationResult> EvaluateAsync(
        string content,
        double threshold = 0.65,
        bool blockProfanity = false,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(content))
            return Task.FromResult(new ModerationResult(false, 0.0, "clean", string.Empty));

        threshold = Math.Clamp(threshold, 0.40, 0.90);
        var normalized = NormalizeText(content);

        if (blockProfanity && ContainsProfanity(normalized))
        {
            return Task.FromResult(new ModerationResult(true, 1.0, "profanity", "обнаружена нецензурная лексика"));
        }

        if (_session != null)
        {
            try
            {
                var inputTensor = new DenseTensor<string>(new[] { 1, 1 });
                inputTensor[0, 0] = normalized;
                var inputs = new List<NamedOnnxValue>
                {
                    NamedOnnxValue.CreateFromTensor(_inputName, inputTensor)
                };

                using var results = _session.Run(inputs);
                var probTensor = results.First(r => r.Name == _probOutputName).AsTensor<float>();
                double score = Math.Round(Math.Clamp(probTensor[0, 1], 0f, 1f), 2);
                bool isUnwanted = score >= threshold;

                string category = "clean";
                string reason = string.Empty;
                if (isUnwanted)
                {
                    if (SpamPatterns.Any(p => normalized.Contains(p, StringComparison.Ordinal)) || UrlRegex().Matches(content).Count >= 3)
                    {
                        category = "spam";
                        reason = "ML-модель выявила признаки спама или фишинга";
                    }
                    else
                    {
                        category = "toxic";
                        reason = "ML-модель определила сообщение как нежелательное";
                    }
                }

                return Task.FromResult(new ModerationResult(isUnwanted, score, category, reason));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка инференса ONNX-модели, выполняется резервная проверка.");
            }
        }

        return Task.FromResult(EvaluateFallback(content, normalized, threshold));
    }

    private static ModerationResult EvaluateFallback(string content, string normalized, double threshold)
    {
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

        score = Math.Min(1.0, Math.Round(score, 2));
        bool isUnwanted = score >= threshold;
        string reason = isUnwanted ? string.Join("; ", reasons) : string.Empty;

        return new ModerationResult(isUnwanted, score, category, reason);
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

    public void Dispose()
    {
        _session?.Dispose();
    }

    private static readonly HashSet<string> ProfanityWhitelist = new(StringComparer.Ordinal)
    {
        "оскорблять", "оскорблят", "оскорбляя", "оскорблял", "оскорбляла", "оскорбляли", "оскорбляешь",
        "употреблять", "употреблят", "употребляя", "употреблял", "употребляла", "употребляли", "употребляешь",
        "истреблять", "истреблят", "углублять", "усугублять", "расслаблять", "ослаблять", "приспособлять",
        "корабль", "корабля", "кораблей", "корабли", "сабля", "сабли", "рубля", "рублей", "дубля", "хлебать",
        "подстрахуй", "застрахуй", "страхуй", "скипидар", "колебания", "колебля"
    };

    private static bool ContainsProfanity(string normalized)
    {
        foreach (Match match in ProfanityRegex().Matches(normalized))
        {
            var word = match.Value;
            if (!ProfanityWhitelist.Contains(word))
                return true;
        }
        return false;
    }

    [GeneratedRegex(@"(?i)(?<![а-яё])(?:ху[йяеиюё][а-яё]*|пизд[а-яё]*|еб[а-яё]+|ёб[а-яё]*|бля[дть][а-яё]*|бля(?:(?![а-яё]))|пидор[а-яё]*|пидар[а-яё]*|мудак[а-яё]*|мудил[а-яё]*|гандон[а-яё]*|залуп[а-яё]*|шлюх[а-яё]*|уеб[а-яё]*|уёб[а-яё]*|наху[йя][а-яё]*|поху[йя][а-яё]*|аху[йеё][а-яё]*|оху[йеё][а-яё]*|пиздц|блять|сука|суки|сучк[а-яё]*|дроч[а-яё]*|отсос[а-яё]*|соси(?:(?![а-яё]))|хер(?:(?![а-яё]))|херн[яеию][а-яё]*|хуйн[а-яё]*|ебан[а-яё]*|ебат[а-яё]*|еблан[а-яё]*|заеб[а-яё]*|проеб[а-яё]*|съеб[а-яё]*|выёб[а-яё]*|выеб[а-яё]*|долбоеб[а-яё]*|долбаеб[а-яё]*|пиздюк[а-яё]*|говн[оаеу][а-яё]*)", RegexOptions.IgnoreCase)]
    private static partial Regex ProfanityRegex();

    [GeneratedRegex(@"https?://\S+", RegexOptions.IgnoreCase)]
    private static partial Regex UrlRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();
}
