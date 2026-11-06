namespace libQBAvalonia.UndoRedo;

public interface IUndoableAction
{
    void Undo();
    void Redo();
}
