using Quizmas.Server.Services;

namespace Quizmas.Tests;

public class QuestionServiceTests
{
    [Fact]
    public void MissingFileIdentifiesThePath()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Assert.Contains(path, Assert.Throws<InvalidDataException>(() => new QuestionService(path)).Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("[null]")]
    [InlineData("""[{"id":1,"question":"Q","answers":["A","B","C","D"]}]""")]
    [InlineData("""[{"id":1,"question":"Q","answers":["A","B","C"],"correctAnswerIndex":1}]""")]
    [InlineData("""[{"id":1,"question":"Q","answers":["A","B","C","D"],"correctAnswerIndex":4}]""")]
    [InlineData("""[{"id":1,"question":"Q","answers":["A","B","C"," c "],"correctAnswerIndex":2}]""")]
    public void RejectsInvalidQuestionFiles(string json)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, json);
            Assert.Contains(path, Assert.Throws<InvalidDataException>(() => new QuestionService(path)).Message);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
