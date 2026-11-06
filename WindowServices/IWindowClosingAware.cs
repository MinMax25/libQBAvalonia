namespace libQBAvalonia.WindowServices;

public interface IWindowClosingAware
{
    Task<bool> OnWindowClosingAsync();
}
