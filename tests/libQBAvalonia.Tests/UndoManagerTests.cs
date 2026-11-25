using libQBAvalonia.UndoRedo;
using Xunit;

namespace libQBAvalonia.Tests;

public class UndoManagerTests
{
    private sealed class RecordingAction(string name, List<string> log) : IUndoableAction
    {
        public void Undo() => log.Add($"undo:{name}");

        public void Redo() => log.Add($"redo:{name}");
    }

    private sealed class CallbackAction(Action undo, Action redo) : IUndoableAction
    {
        public void Undo() => undo();

        public void Redo() => redo();
    }

    private sealed class Target
    {
        public int Value { get; set; }
    }

    private readonly List<string> _log = [];

    private readonly UndoManager _manager = new();

    private RecordingAction Action(string name) => new(name, _log);

    [Fact]
    public void NewManager_CannotUndoOrRedo_AndEmptyOperationsDoNothing()
    {
        var raised = new List<string?>();
        _manager.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        _manager.Undo();
        _manager.Redo();

        Assert.False(_manager.CanUndo);
        Assert.False(_manager.CanRedo);
        Assert.Empty(raised);
    }

    [Fact]
    public void PushAction_EnablesUndoAndNotifiesBothStates()
    {
        var raised = new List<string?>();
        _manager.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        _manager.PushAction(Action("a"));

        Assert.True(_manager.CanUndo);
        Assert.False(_manager.CanRedo);
        Assert.Contains(nameof(IUndoManager.CanUndo), raised);
        Assert.Contains(nameof(IUndoManager.CanRedo), raised);
    }

    [Fact]
    public void UndoAndRedo_FollowLastInFirstOutOrder()
    {
        _manager.PushAction(Action("a"));
        _manager.PushAction(Action("b"));

        _manager.Undo();
        _manager.Undo();

        Assert.Equal(["undo:b", "undo:a"], _log);
        Assert.False(_manager.CanUndo);
        Assert.True(_manager.CanRedo);

        _log.Clear();
        _manager.Redo();
        _manager.Redo();

        Assert.Equal(["redo:a", "redo:b"], _log);
        Assert.True(_manager.CanUndo);
        Assert.False(_manager.CanRedo);
    }

    [Fact]
    public void PushingAfterUndo_DiscardsTheRedoHistory()
    {
        _manager.PushAction(Action("a"));
        _manager.Undo();
        Assert.True(_manager.CanRedo);

        _manager.PushAction(Action("b"));

        Assert.False(_manager.CanRedo);
        _log.Clear();
        _manager.Redo();
        Assert.Empty(_log);
    }

    [Fact]
    public void ActionsPushedWhileUndoOrRedoIsRunning_AreIgnored()
    {
        var executingDuringUndo = false;
        var reentrant = Action("reentrant");
        var action = new CallbackAction(
            undo: () =>
            {
                executingDuringUndo = _manager.IsExecutingUndoRedo;
                _manager.PushAction(reentrant);
            },
            redo: () => _manager.PushAction(reentrant));
        _manager.PushAction(action);

        _manager.Undo();
        _manager.Redo();

        Assert.True(executingDuringUndo);
        Assert.False(_manager.IsExecutingUndoRedo);

        // 実行中に積まれた操作は履歴に入らず、元の操作だけが1件残る
        _manager.Undo();
        Assert.False(_manager.CanUndo);
        Assert.True(_manager.CanRedo);
    }

    [Fact]
    public void Clear_RemovesBothHistoriesAndNotifies()
    {
        _manager.PushAction(Action("a"));
        _manager.PushAction(Action("b"));
        _manager.Undo();
        var raised = new List<string?>();
        _manager.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        _manager.Clear();

        Assert.False(_manager.CanUndo);
        Assert.False(_manager.CanRedo);
        Assert.Contains(nameof(IUndoManager.CanUndo), raised);
        Assert.Contains(nameof(IUndoManager.CanRedo), raised);
    }

    [Fact]
    public void RegisterPropertyChange_UndoesAndRedoesTheValue()
    {
        var target = new Target { Value = 2 };

        _manager.RegisterPropertyChange(() => target.Value, 1, 2);
        _manager.Undo();
        Assert.Equal(1, target.Value);

        _manager.Redo();
        Assert.Equal(2, target.Value);
    }

    [Fact]
    public void DoExtension_PushesTheAction()
    {
        _manager.Do(Action("a"));

        Assert.True(_manager.CanUndo);
        _manager.Undo();
        Assert.Equal(["undo:a"], _log);
    }
}

public class PropertyChangeActionTests
{
    private sealed class Target
    {
        public string Name { get; set; } = "";

        public int Count { get; set; }
    }

    [Fact]
    public void UndoAndRedo_SetTheRecordedValues()
    {
        var target = new Target { Name = "new" };
        var action = new PropertyChangeAction<string>(() => target.Name, "old", "new");

        action.Undo();
        Assert.Equal("old", target.Name);

        action.Redo();
        Assert.Equal("new", target.Name);
    }

    [Fact]
    public void EachActionOnlyTouchesItsOwnProperty()
    {
        var target = new Target { Name = "n", Count = 5 };
        var action = new PropertyChangeAction<int>(() => target.Count, 1, 5);

        action.Undo();

        Assert.Equal(1, target.Count);
        Assert.Equal("n", target.Name);
    }

    [Fact]
    public void ExpressionThatIsNotAMemberAccess_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => new PropertyChangeAction<int>(() => 1, 0, 1));
    }
}

public class CompoundUndoableActionTests
{
    private sealed class RecordingAction(string name, List<string> log) : IUndoableAction
    {
        public void Undo() => log.Add($"undo:{name}");

        public void Redo() => log.Add($"redo:{name}");
    }

    private readonly List<string> _log = [];

    [Fact]
    public void NewCompound_IsEmpty_AndBecomesNonEmptyAfterAdd()
    {
        var compound = new CompoundUndoableAction();
        Assert.True(compound.IsEmpty);

        compound.Add(new RecordingAction("a", _log));

        Assert.False(compound.IsEmpty);
    }

    [Fact]
    public void Undo_RunsInReverseOrder_AndRedo_RunsInOriginalOrder()
    {
        var compound = new CompoundUndoableAction();
        compound.Add(new RecordingAction("a", _log));
        compound.Add(new RecordingAction("b", _log));
        compound.Add(new RecordingAction("c", _log));

        compound.Undo();
        Assert.Equal(["undo:c", "undo:b", "undo:a"], _log);

        _log.Clear();
        compound.Redo();
        Assert.Equal(["redo:a", "redo:b", "redo:c"], _log);
    }

    [Fact]
    public void Add_RejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new CompoundUndoableAction().Add(null!));
    }

    [Fact]
    public void CompoundActionIsOneStepForTheUndoManager()
    {
        var manager = new UndoManager();
        var compound = new CompoundUndoableAction();
        compound.Add(new RecordingAction("a", _log));
        compound.Add(new RecordingAction("b", _log));
        manager.PushAction(compound);

        manager.Undo();

        Assert.Equal(["undo:b", "undo:a"], _log);
        Assert.False(manager.CanUndo);
    }
}
