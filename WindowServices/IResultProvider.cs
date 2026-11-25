namespace libQBAvalonia.WindowServices;

public interface IResultProvider<TResult>
{
    TResult? GetResult();
}
