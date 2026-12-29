using CodeVisual.Recorder;

namespace CodeVisual.Tests;

public class MaskingTests
{
    [Theory]
    [InlineData("password")]
    [InlineData("UserPassword")]
    [InlineData("access_token")]
    [InlineData("x-api-key")]
    [InlineData("OTP")]
    [InlineData("Authorization")]
    [InlineData("Set-Cookie")]
    public void Recognizes_secret_names(string name) => Assert.True(SecretMask.IsSecretName(name));

    [Theory]
    [InlineData("Item")]
    [InlineData("Quantity")]
    [InlineData("option")]
    public void Leaves_normal_names_alone(string name) => Assert.False(SecretMask.IsSecretName(name));

    [Theory]
    [InlineData("login password=hunter2 done")]
    [InlineData("""{"password":"hunter2","a":1}""")]
    [InlineData("""{"password": "my hunter2 pass"}""")]
    [InlineData("""{\"password\":\"hunter2\"}""")]
    [InlineData("Authorization: Bearer hunter2abc")]
    [InlineData("Server=x;Pwd=hunter2;Database=y")]
    [InlineData("token: 'hunter2'")]
    [InlineData("/reset?otp=hunter2&x=1")]
    public void Masks_secrets_inside_text(string text)
    {
        var masked = SecretMask.Text(text);
        Assert.DoesNotContain("hunter2", masked);
        Assert.Contains(SecretMask.Hidden, masked);
    }

    [Theory]
    [InlineData("App.PasswordEncryptionService", "Verify", """{"cipherText":"hunter2","plainText":"hunter2","other":["hunter2",1234]}""")]
    [InlineData("App.Tools", "Check", """{"plainText":"hunter2","pin":{"passphrase":"hunter2"}}""")]
    [InlineData("App.TokenService", "Make", "\"hunter2\"")]
    [InlineData("App.Users", "HashIt", """{"value":"hunter2"}""")]
    public void Functions_that_work_with_secrets_show_no_values(string className, string function, string json)
    {
        var data = SecretMask.Data(json, className, function);
        Assert.DoesNotContain("hunter2", data);
        Assert.DoesNotContain("1234", data);
    }

    [Fact]
    public void Other_data_and_yes_or_no_stay_readable()
    {
        Assert.Equal("true", SecretMask.Data("true", "App.PasswordService", "Verify"));
        Assert.Equal("""{"name":"Tea","count":2,"token":null}""", SecretMask.Data("""{"name":"Tea","count":2,"token":null}""", "App.Secrets.Orders", "Save"));
    }

    [Fact]
    public void JSON_stays_valid_after_masking() =>
        Assert.Equal("""{"password":"****","a":1}""", SecretMask.Text("""{"password":"x y","a":1}"""));

    [Fact]
    public void In_code_only_literal_values_are_masked()
    {
        Assert.Equal("var token = GetToken();", SecretMask.Code("var token = GetToken();"));
        Assert.Equal("""string apiKey = "****";""", SecretMask.Code("""string apiKey = "abc123";"""));
        Assert.Equal("""config["Password"] = "****";""", SecretMask.Code("""config["Password"] = "abc";"""));
    }
}
