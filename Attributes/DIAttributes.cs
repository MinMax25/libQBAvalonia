using Avalonia.Controls;

namespace libQBAvalonia.Attributes;

public abstract class DIAttribute
    : Attribute
{
    public Type? Type1 { get; set; }
    public Type? Type2 { get; set; }

    public DIAttribute(Type? value1 = null, Type? value2 = null)
    {
        this.Type1 = value1;
        this.Type2 = value2;
    }
}

public class DIWindowAttribute<TWindow>
    : DIAttribute
    where TWindow : Window
{
    public DIWindowAttribute() : base(typeof(TWindow))
    {
    }
}

public class DIWindowAttribute<TInterface, TWindow>
    : DIAttribute
    where TInterface : class
    where TWindow : Window
{
    public DIWindowAttribute() : base(typeof(TInterface), typeof(TWindow))
    {
    }
}

// ナビゲーション対象ページのキャッシュ方式
public enum PageCacheMode
{
    // 表示のたびにView/ViewModelを新規生成し、離脱時に破棄する(既定)
    Disabled,

    // 初回表示時に生成し、以降は同じインスタンスを再利用する。アプリ終了時に破棄する
    Enabled
}

// ページ属性の共通基底。キャッシュ方式をジェネリック型引数なしで参照するために使う
public abstract class DIPageAttribute
    : DIAttribute
{
    public PageCacheMode CacheMode { get; set; } = PageCacheMode.Disabled;

    protected DIPageAttribute(Type value) : base(value)
    {
    }
}

// ViewModelに付与する。View/ViewModelのDI登録に加え、ナビゲーション対象として登録する
public class DIPageAttribute<T>
    : DIPageAttribute
    where T : UserControl
{
    public DIPageAttribute() : base(typeof(T))
    {
    }
}

// ナビゲーション対象にしない通常のUserControlとViewModelをDI登録する
public class DIUserControlAttribute<T>
    : DIAttribute
    where T : UserControl
{
    public DIUserControlAttribute() : base(typeof(T))
    {
    }
}

public class DISingletonAttribute
    : DIAttribute
{
}

public class DISingletonAttribute<T>
    : DIAttribute
{
    public DISingletonAttribute() : base(typeof(T))
    {
    }
}
