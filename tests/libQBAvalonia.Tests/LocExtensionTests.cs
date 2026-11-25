using Avalonia.Controls;
using Avalonia.Data;
using libQBAvalonia.Localization;
using Xunit;

namespace libQBAvalonia.Tests;

public class LocExtensionTests
{
    private sealed class EmptyServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }

    private static readonly IServiceProvider Provider = new EmptyServiceProvider();

    private static TextBlock BindText(string key)
    {
        var binding = Assert.IsType<Binding>(new LocExtension(key).ProvideValue(Provider));
        var textBlock = new TextBlock();
        textBlock.Bind(TextBlock.TextProperty, binding);
        return textBlock;
    }

    private static Task RunInSession(Action body)
        => HeadlessTestSession.Instance.Value.Dispatch(body, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ProvideValue_WithoutAKey_ReturnsAnEmptyString(string? key)
    {
        var value = new LocExtension { Key = key }.ProvideValue(Provider);

        Assert.Equal(string.Empty, value);
    }

    [Fact]
    public async Task BoundText_ShowsTheTranslation_AndFollowsTheLanguageSwitch()
    {
        await RunInSession(() =>
        {
            var manager = LocalizationManager.Instance;
            manager.RegisterResourceManager(TestResources.Group, TestResources.ResourceManager);
            try
            {
                manager.SetCulture("en-US");
                var textBlock = BindText($"{TestResources.Group}.Title_TextInput");
                Assert.Equal("Text Input", textBlock.Text);

                manager.SetCulture("ja-JP");
                Assert.Equal("テキスト入力", textBlock.Text);

                manager.SetCulture("en-US");
                Assert.Equal("Text Input", textBlock.Text);
            }
            finally
            {
                manager.SetCulture("en-US");
            }
        });
    }

    [Fact]
    public async Task ConstructorKey_AndKeyProperty_ProduceTheSameBinding()
    {
        await RunInSession(() =>
        {
            var manager = LocalizationManager.Instance;
            manager.RegisterResourceManager(TestResources.Group, TestResources.ResourceManager);
            manager.SetCulture("en-US");
            var key = $"{TestResources.Group}.Title_Collections";

            var fromConstructor = BindText(key);
            var binding = Assert.IsType<Binding>(new LocExtension { Key = key }.ProvideValue(Provider));
            var fromProperty = new TextBlock();
            fromProperty.Bind(TextBlock.TextProperty, binding);

            Assert.Equal("Collections", fromConstructor.Text);
            Assert.Equal(fromConstructor.Text, fromProperty.Text);
        });
    }

    [Fact]
    public async Task UnknownKeyWithAGroup_ShowsOnlyThePartAfterTheLastSeparator()
    {
        await RunInSession(() =>
        {
            var textBlock = BindText("No.Such.Group.KeyPart_ForTest");

            Assert.Equal("KeyPart_ForTest", textBlock.Text);
        });
    }

    [Fact]
    public async Task UnknownKeyWithoutAGroup_ShowsTheKeyItself()
    {
        await RunInSession(() =>
        {
            var textBlock = BindText("NoSuchKeyWithoutGroup_ForTest");

            Assert.Equal("NoSuchKeyWithoutGroup_ForTest", textBlock.Text);
        });
    }
}
