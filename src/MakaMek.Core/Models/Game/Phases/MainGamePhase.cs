using Sanet.MakaMek.Core.Data.Game.Commands;
using Sanet.MakaMek.Core.Data.Game.Commands.Client;
using Sanet.MakaMek.Core.Data.Game.Commands.Server;

namespace Sanet.MakaMek.Core.Models.Game.Phases;

public abstract class MainGamePhase : GamePhase
{
    private readonly TurnOrder _turnOrder;
    private int _remainingUnits;

    protected MainGamePhase(ServerGame game) : base(game)
    {
        _turnOrder = new TurnOrder();
    }

    public override void Enter()
    {
        CalculateTurnOrder(_turnOrder);
        SetNextPlayerActive();
    }

    /// <summary>
    /// Every alive unit acts by default. A phase in which only some units act overrides this.
    /// </summary>
    protected virtual void CalculateTurnOrder(TurnOrder turnOrder) =>
        turnOrder.CalculateOrder(Game.InitiativeOrder);

    private void SetNextPlayerActive()
    {
        var nextStep = _turnOrder.GetNextStep();
        if (nextStep == null)
        {
            Game.TransitionToNextPhase(Name);
            return;
        }

        _remainingUnits = nextStep.UnitsToMove;
        Game.SetActivePlayer(nextStep.Player, _remainingUnits);
    }

    protected void HandleUnitAction(IGameCommand command, Guid playerId)
    {
        if (playerId != Game.PhaseStepState?.ActivePlayer.Id
            || (command is IClientUnitCommand unitCommand && !IsActivePlayersUnit(unitCommand.UnitId)))
        {
            RejectCommand(command);
            return;
        }

        ProcessCommand(command);

        if (!ShouldFinalizeUnitsTurn(command))
            return;

        _remainingUnits--;
        if (_remainingUnits <= 0)
        {
            SetNextPlayerActive();
            return;
        }
        Game.SetActivePlayer(Game.PhaseStepState?.ActivePlayer, _remainingUnits);
    }

    /// <summary>
    /// When false, the phase does not advance the per-step unit counter or republish the active player
    /// after this command (e.g. walk into water fall with standup still pending).
    /// </summary>
    protected virtual bool ShouldFinalizeUnitsTurn(IGameCommand command) => true;

    /// <summary>
    /// Tells the sender its command was not applied, so it does not wait for the acknowledgement
    /// timeout before it can act again.
    /// </summary>
    protected void RejectCommand(IGameCommand command, ErrorCode errorCode = ErrorCode.InvalidGameState)
    {
        Game.CommandPublisher.PublishCommand(new ErrorCommand
        {
            GameOriginId = Game.Id,
            IdempotencyKey = (command as IClientCommand)?.IdempotencyKey,
            ErrorCode = errorCode,
            Timestamp = DateTime.UtcNow
        });
    }

    private bool IsActivePlayersUnit(Guid unitId) =>
        Game.PhaseStepState?.ActivePlayer.Units.Any(unit => unit.Id == unitId) == true;

    protected abstract void ProcessCommand(IGameCommand command);
}
