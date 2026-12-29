using System.Text.Json;
using CodeVisual.Recorder;

namespace CodeVisual.Tests;

public class DataDescriberTests
{
    private class Loop
    {
        public string Name => "a";
        public Loop Me => this;
        public string Broken => throw new InvalidOperationException();
    }

    [Fact]
    public void Masks_nested_passwords()
    {
        var json = DataDescriber.Value(new { User = "tanu", Login = new { Password = "hunter2", Otp = 1234 } });
        Assert.DoesNotContain("hunter2", json);
        Assert.DoesNotContain("1234", json);
        Assert.Contains("tanu", json);
    }

    [Fact]
    public void Masks_secret_dictionary_keys() =>
        Assert.DoesNotContain("hunter2", DataDescriber.Value(new Dictionary<string, object> { ["api_key"] = "hunter2" }));

    [Fact]
    public void Circular_data_and_broken_properties_do_not_crash()
    {
        var json = DataDescriber.Value(new { Item = new Loop() });
        JsonDocument.Parse(json);
    }

    [Fact]
    public void Only_the_first_items_of_a_big_list_are_kept()
    {
        var json = DataDescriber.Value(Enumerable.Range(1, 1000).ToList());
        Assert.Equal("""[1,2,3,4,5,"... 1000 in total"]""", json);
    }

    [Fact]
    public void Queries_are_not_run()
    {
        var ran = false;
        var query = Enumerable.Range(1, 3).Where(_ => ran = true);
        DataDescriber.Value(query);
        Assert.False(ran);
    }
}
