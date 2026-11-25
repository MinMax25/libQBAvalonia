using libQBAvalonia.UndoRedo;
using Xunit;

namespace libQBAvalonia.Tests;

// UndoManagerの例外時の契約：
// - アクションが投げた例外は呼び出し元へ伝播する
// - 失敗したUndo／Redoによって履歴は移動しない
// - 実行中フラグは復元される
// - 操作対象データの原子性・ロールバックは保証しない（履歴の状態と操作対象データの状態は別）
public class UndoManagerExceptionTests
{
    private sealed class FailingAction(List<string> log) : IUndoableAction
    {
        public bool FailOnUndo { get; set; }

        public bool FailOnRedo { get; set; }

        public void Undo()
        {
            log.Add("undo:failing");
            if (FailOnUndo)
            {
                throw new InvalidOperationException("undo failed");
            }
        }

        public void Redo()
        {
            log.Add("redo:failing");
            if (FailOnRedo)
            {
                throw new InvalidOperationException("redo failed");
            }
        }
    }

    private sealed class RecordingAction(string name, List<string> log) : IUndoableAction
    {
        public void Undo() => log.Add($"undo:{name}");

        public void Redo() => log.Add($"redo:{name}");
    }

    private readonly List<string> _log = [];

    private readonly UndoManager _manager = new();

    [Fact]
    public void FailingUndo_PropagatesTheException_AndKeepsTheHistoryAndRestoresTheFlag()
    {
        var action = new FailingAction(_log) { FailOnUndo = true };
        _manager.PushAction(action);

        var ex = Assert.Throws<InvalidOperationException>(() => _manager.Undo());

        Assert.Equal("undo failed", ex.Message);
        Assert.True(_manager.CanUndo);
        Assert.False(_manager.CanRedo);
        Assert.False(_manager.IsExecutingUndoRedo);
    }

    [Fact]
    public void AfterAFailedUndo_TheSameActionCanBeRetried()
    {
        var action = new FailingAction(_log) { FailOnUndo = true };
        _manager.PushAction(action);
        Assert.Throws<InvalidOperationException>(() => _manager.Undo());

        action.FailOnUndo = false;
        _manager.Undo();

        Assert.False(_manager.CanUndo);
        Assert.True(_manager.CanRedo);
        Assert.Equal(["undo:failing", "undo:failing"], _log);
    }

    [Fact]
    public void FailingRedo_PropagatesTheException_AndKeepsTheHistoryAndRestoresTheFlag()
    {
        var action = new FailingAction(_log) { FailOnRedo = true };
        _manager.PushAction(action);
        _manager.Undo();

        var ex = Assert.Throws<InvalidOperationException>(() => _manager.Redo());

        Assert.Equal("redo failed", ex.Message);
        Assert.False(_manager.CanUndo);
        Assert.True(_manager.CanRedo);
        Assert.False(_manager.IsExecutingUndoRedo);
    }

    [Fact]
    public void FailureInTheMiddleOfACompoundAction_LeavesEarlierStepsApplied_AndTheHistoryUnchanged()
    {
        var compound = new CompoundUndoableAction();
        compound.Add(new RecordingAction("first", _log));
        compound.Add(new FailingAction(_log) { FailOnUndo = true });
        compound.Add(new RecordingAction("last", _log));
        _manager.PushAction(compound);

        Assert.Throws<InvalidOperationException>(() => _manager.Undo());

        // 逆順のUndoで最後の操作は実行済み、途中で失敗し、最初の操作は未実行。
        // 操作対象データは部分的に変更されたままで、ロールバックはされない（復旧は呼び出し側の責務）
        Assert.Equal(["undo:last", "undo:failing"], _log);
        Assert.True(_manager.CanUndo);
        Assert.False(_manager.CanRedo);
    }

    [Fact]
    public void ManagerKeepsWorking_ForOtherActionsAfterAFailure()
    {
        _manager.PushAction(new RecordingAction("first", _log));
        var failing = new FailingAction(_log) { FailOnUndo = true };
        _manager.PushAction(failing);
        Assert.Throws<InvalidOperationException>(() => _manager.Undo());

        // 失敗した操作が先頭に残るため、それ以前の履歴へは到達できない（履歴は移動しない）
        Assert.True(_manager.CanUndo);
        _manager.PushAction(new RecordingAction("new", _log));
        _manager.Undo();

        Assert.Equal("undo:new", _log[^1]);
        Assert.False(_manager.IsExecutingUndoRedo);
    }
}
