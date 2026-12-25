using System.Text.Json;

namespace Quizmas.Server.Services;

public record Question(int Id, string Text, string[] Answers, int CorrectAnswerIndex);

public class QuestionService
{
    private readonly List<Question> _questions = [];

    public int Count => _questions.Count;
    public Question Get(int number) => _questions[number - 1];

    public QuestionService(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            var entries = JsonSerializer.Deserialize<Entry?[]>(file, JsonSerializerOptions.Web);
            if (entries is not { Length: > 0 })
                throw new InvalidDataException($"No questions found in {path}.");

            var ids = new HashSet<int>();
            foreach (var entry in entries)
            {
                if (entry is null || entry.Id <= 0 || !ids.Add(entry.Id) ||
                    string.IsNullOrWhiteSpace(entry.Question) ||
                    entry.Answers is not { Length: 4 } answers || answers.Any(string.IsNullOrWhiteSpace) ||
                    answers.Select(a => a.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 4 ||
                    entry.CorrectAnswerIndex is not (>= 0 and < 4))
                {
                    throw new InvalidDataException($"Invalid question #{_questions.Count + 1} in {path}. " +
                        "Expected a unique positive ID, question text, four distinct answers and a correctAnswerIndex from 0 to 3.");
                }

                _questions.Add(new Question(entry.Id, entry.Question, answers, entry.CorrectAnswerIndex.Value));
            }
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid questions JSON in {path}: {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new InvalidDataException($"Cannot read questions from {path}: {ex.Message}", ex);
        }
    }

    private record Entry(int Id, string? Question, string[]? Answers, int? CorrectAnswerIndex);
}
