using System;
using System.Collections.Generic;
using System.Linq;
using DungeonDelver.Model.Abilities;
using DungeonDelver.Model.Creatures;

namespace DungeonDelver.Core.Combat;

public enum CombatState { InProgress, Victory, Defeat, Stalemate }

public sealed record StepResult(
    string Actor, string Target, int TargetHp, 
    string? AbilityName, int Calculated, int Dealt, 
    bool TargetDied, int Round, CombatState StateAfter);

public class CombatEncounter {
    private readonly Player _player;
    private readonly List<Creature> _monsters;
    private readonly List<Creature> _combatants;
    private int _actorCursor = 0;    // effectively a current combatant "pointer"
    private int _abilityCursor = 0;
    private readonly int _maxRounds;
    private int _round;
    private CombatState _state;
    private bool IsCombatFinished => _state != CombatState.InProgress;


    public CombatEncounter(Player player, List<Creature> monsters, int maxRounds = 100) {
        ArgumentNullException.ThrowIfNull(player);
        if (!player.IsAlive) throw new CombatEncounterException("You have died, game over.");
        ArgumentNullException.ThrowIfNull(monsters);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRounds);
        
        if (monsters.Count is < 1 or > 3)
            throw new ArgumentOutOfRangeException(nameof(monsters), monsters.Count, "Combat needs 1 to 3 monsters.");
        
        foreach (var creature in monsters) {
            ArgumentNullException.ThrowIfNull(creature);
            if (!creature.IsAlive)
                throw new ArgumentException($"Monster '{creature.Name}' is already dead.", nameof(monsters));
        }
        
        _combatants = [player, .. monsters]; // must be a shallow copy
        _player = player;
        _monsters = [.. monsters];
        _maxRounds = maxRounds;
        _round = 1;
        _actorCursor = 0;
        _state = CombatState.InProgress;
    }

    public StepResult Step() {
        if (IsCombatFinished)
            throw new InvalidOperationException("Combat is over.");
        
        var actor  = _combatants[_actorCursor];
        var target = ChooseTarget(actor);
        
        var ability = ChooseAbility(actor.Abilities);
        
        var calculatedDamage = ability == null 
                ? 0
                :CombatCalculator.CalculateDamage(ability, actor.AttackPower);
        var damageDealt = target.Damage(calculatedDamage);
        var targetDied = !target.IsAlive;
        var currentRound = _round;
        
        EvaluateState();
        if (!IsCombatFinished) // Avoids possible infinite loops
            AdvanceCursors(actor.Abilities.Count);
        
        //TODO
        // 1. The constructor still takes List<Creature> and doesn't reject duplicates.
        // 2. StepResult identifies creatures by name.
        return new StepResult(actor.Name, target.Name, target.CurrentHp,  ability?.Name, calculatedDamage, damageDealt, targetDied, currentRound, _state);
    }

    private Creature ChooseTarget(Creature actor) {
        // player targets closest living monster.
        // monster targets player
        return actor == _player
            ? _monsters.First(x => x.IsAlive)
            : _player;
    }

    private Ability? ChooseAbility(IReadOnlyList<Ability> abilities) {
        return abilities.Count == 0
            ? null
            : abilities[_abilityCursor % abilities.Count]; // % abilities.Count is for additional safety
    }

    private void EvaluateState() {
         if (!_player.IsAlive) {
            _state = CombatState.Defeat;
         } else if (!_monsters.Any(x => x.IsAlive)) {
            _state = CombatState.Victory;
         } else if (_round > _maxRounds) {
            _state = CombatState.Stalemate;
         }
    }

    private void AdvanceCursors(int abilityCount) {
        _abilityCursor = abilityCount == 0
            ? 0
            : (_abilityCursor + 1) % abilityCount; //advance _abilityCursor
        
        if (_abilityCursor != 0) return; // guard instead of nested
        
        // skip dead monsters, advance _actorCursor
        do {
            _actorCursor = (_actorCursor + 1) % _combatants.Count;
            if (_actorCursor == 0)
                _round++;
        } while (!_combatants[_actorCursor].IsAlive);
    }
    
}
