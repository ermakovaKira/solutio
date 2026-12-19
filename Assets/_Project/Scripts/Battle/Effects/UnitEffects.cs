using System;

namespace Solutio.Battle
{
    /// <summary>
    /// Боевое состояние эффектов одной единицы. Щиты, замедления, ускорения и т.п. не складываются
    /// сверх лимитов. Чистый C#, без Unity-объектов.
    /// </summary>
    public sealed class UnitEffects
    {
        private int _shield;
        private float _shieldTimeLeft;

        private int _hasteStacks;
        private float _hasteTimeLeft;
        private float _hastePerStack;

        private int _shredStacks;
        private float _shredTimeLeft;
        private int _shredPerStack;

        private float _regenReductionTimeLeft;
        private float _speedBuffTimeLeft;
        private float _takenReduceTimeLeft;

        /// <summary>Усиление скорости атаки от баффа поддержки (доля). Истекает по таймеру.</summary>
        public float AttackSpeedBuffFraction { get; private set; }

        /// <summary>Снижение входящего урона от «Кикиморы» (доля). Истекает по таймеру.</summary>
        public float DamageTakenReductionFraction { get; private set; }

        /// <summary>Следующий удар по владельцу снижен (Банник). Снимается после удара.</summary>
        public bool FirstHitReductionArmed { get; set; }

        /// <summary>Аура поддержки: замедление атаки врагам (доля). Сбрасывается каждый шаг.</summary>
        public float AuraSlowAttackFraction { get; set; }

        /// <summary>Аура поддержки: прибавка урона союзникам (доля). Сбрасывается каждый шаг.</summary>
        public float AuraDamageFraction { get; set; }

        /// <summary>Аура поддержки: плоская прибавка урона союзникам. Сбрасывается каждый шаг.</summary>
        public int AuraFlatDamage { get; set; }

        /// <summary>Аура поддержки: прибавка урона керри (доля). Сбрасывается каждый шаг.</summary>
        public float AuraCarryDamageFraction { get; set; }

        private readonly System.Collections.Generic.List<int> _maxHpSources = new System.Collections.Generic.List<int>(2);

        /// <summary>Аура регенерации от поддержки (доля ЗДР в секунду). Сбрасывается каждый шаг.</summary>
        public float AuraRegenFraction { get; set; }

        /// <summary>Прибавка макс. ЗДР от источника уже выдана (аура не суммируется сама с собой).</summary>
        public bool MaxHpBonusFrom(int sourceId) => _maxHpSources.Contains(sourceId);

        /// <summary>Запоминает источник прибавки макс. ЗДР.</summary>
        public void MarkMaxHpBonus(int sourceId) => _maxHpSources.Add(sourceId);

        /// <summary>Замедление движения (доля). Сбрасывается каждый шаг аурой.</summary>
        public float MoveSlowFraction { get; set; }

        private readonly DamageOverTime _burn = new DamageOverTime();
        private readonly DamageOverTime _bleed = new DamageOverTime();

        /// <summary>Вампиризм от предметов (доля урона).</summary>
        public float LifestealFraction { get; private set; }

        /// <summary>Отражение от предметов (доля урона).</summary>
        public float ReflectFraction { get; private set; }

        /// <summary>Текущий щит, ЗДР.</summary>
        public int Shield => _shield;

        /// <summary>Сколько секунд щит ещё держится.</summary>
        public float ShieldTimeLeft => _shieldTimeLeft;

        /// <summary>Накопленная готовность периодического пассива, секунд.</summary>
        public float PassiveCharge { get; set; }

        /// <summary>Число атак этой единицы (для «каждого N-го удара»).</summary>
        public int HitCount { get; set; }

        /// <summary>Кощей уже возродился в этом бою.</summary>
        public bool SelfReviveUsed { get; set; }

        /// <summary>Дробный остаток регенерации, ЗДР.</summary>
        public float RegenRemainder { get; set; }

        /// <summary>Секунд без получения урона.</summary>
        public float TimeSinceDamaged { get; private set; }

        /// <summary>Оставшееся оглушение, секунд.</summary>
        public float StunTimeLeft { get; private set; }

        /// <summary>Единица оглушена и не атакует.</summary>
        public bool IsStunned => StunTimeLeft > 0f;

        /// <summary>Замедление скорости атаки (доля).</summary>
        public float SlowFraction { get; private set; }

        /// <summary>Сколько секунд держится замедление.</summary>
        public float SlowTimeLeft { get; private set; }

        /// <summary>Ускорение атаки от стаков (доля).</summary>
        public float HasteFraction => _hasteStacks * _hastePerStack;

        /// <summary>Стаки ускорения атаки.</summary>
        public int HasteStacks => _hasteStacks;

        /// <summary>Множитель интервала атаки: замедление увеличивает, ускорение уменьшает.</summary>
        public float AttackIntervalScale => (1f + SlowFraction + AuraSlowAttackFraction) / (1f + HasteFraction + AttackSpeedBuffFraction);

        /// <summary>Снижение регенерации (доля), например от «Лихорадки».</summary>
        public float RegenReductionFraction { get; private set; }

        /// <summary>Броня от собственного пассива (Святогор).</summary>
        public int SelfArmorBonus { get; set; }

        /// <summary>Броня от чужой ауры (Чур).</summary>
        public int AuraArmorBonus { get; set; }

        /// <summary>Стаки снижения брони (Шишига).</summary>
        public int ShredStacks => _shredStacks;

        /// <summary>Итоговая прибавка брони: пассив, аура минус снижение от стаков. Может быть отрицательной.</summary>
        public int ArmorBonus => SelfArmorBonus + AuraArmorBonus + StaticItemArmor + DynamicItemArmor - _shredStacks * _shredPerStack;

        /// <summary>Постоянная броня от предметов (Titan Carapace).</summary>
        public int StaticItemArmor { get; set; }

        /// <summary>Броня от предметов по условию: по времени, по ЗДР (пересчитывается каждый шаг).</summary>
        public int DynamicItemArmor { get; set; }

        /// <summary>Множитель скорости пассивов (Oblivion Matrix: +15% к частоте срабатывания).</summary>
        public float PassiveRateScale { get; set; } = 1f;

        /// <summary>Таймер «ЗДР не ниже 1» (Aegis of Immortality). Пока > 0, урон не убивает.</summary>
        public float HpFloorTimeLeft { get; private set; }

        /// <summary>Включает ЗДР ≥ 1 на заданное время.</summary>
        public void ApplyHpFloor(float duration)
        {
            if (duration > HpFloorTimeLeft)
            {
                HpFloorTimeLeft = duration;
            }
        }

        /// <summary>Множитель скорости движения: 1 — без замедления, минимум 0.2.</summary>
        public float MoveSpeedScale => 1f - (MoveSlowFraction > 0.8f ? 0.8f : MoveSlowFraction);

        /// <summary>Источник горения (для засчитывания урона).</summary>
        public BattleUnit BurnSource => _burn.Source;

        /// <summary>Источник кровотечения (для засчитывания урона).</summary>
        public BattleUnit BleedSource => _bleed.Source;

        /// <summary>Бафф скорости атаки от поддержки: берётся больший процент, длительность обновляется.</summary>
        public void ApplyAttackSpeedBuff(float fraction, float duration)
        {
            float clamped = EffectLimits.ClampPercent(fraction);
            if (duration <= 0f || clamped <= 0f)
            {
                return;
            }

            if (clamped > AttackSpeedBuffFraction)
            {
                AttackSpeedBuffFraction = clamped;
            }

            _speedBuffTimeLeft = Math.Max(duration, _speedBuffTimeLeft);
        }

        /// <summary>Снижение входящего урона: берётся большая доля, длительность обновляется.</summary>
        public void ApplyDamageTakenReduction(float fraction, float duration)
        {
            float clamped = EffectLimits.ClampPercent(fraction);
            if (duration <= 0f || clamped <= 0f)
            {
                return;
            }

            if (clamped > DamageTakenReductionFraction)
            {
                DamageTakenReductionFraction = clamped;
            }

            _takenReduceTimeLeft = Math.Max(duration, _takenReduceTimeLeft);
        }

        /// <summary>Задаёт вампиризм от предметов с учётом потолка лимитов.</summary>
        public void SetLifesteal(float fraction)
        {
            LifestealFraction = EffectLimits.ClampPercent(fraction);
        }

        /// <summary>Задаёт отражение от предметов с учётом потолка лимитов.</summary>
        public void SetReflect(float fraction)
        {
            ReflectFraction = EffectLimits.ClampPercent(fraction);
        }

        /// <summary>
        /// Выдаёт щит. Величина ограничена 25% макс. ЗДР. Щит не складывается с текущим: остаётся больший.
        /// </summary>
        public void GrantShield(int amount, float duration, int maxHp)
        {
            if (duration <= 0f || maxHp <= 0)
            {
                return;
            }

            int capped = EffectLimits.ClampFlat(maxHp, amount);
            if (capped <= 0)
            {
                return;
            }

            if (capped > _shield)
            {
                _shield = capped;
            }

            _shieldTimeLeft = Math.Max(duration, _shieldTimeLeft);
        }

        /// <summary>Поглощает урон щитом. Возвращает урон, который прошёл сквозь щит.</summary>
        public int Absorb(int damage)
        {
            if (damage <= 0)
            {
                return 0;
            }

            if (_shield <= 0)
            {
                return damage;
            }

            int absorbed = damage < _shield ? damage : _shield;
            _shield -= absorbed;
            if (_shield == 0)
            {
                _shieldTimeLeft = 0f;
            }

            return damage - absorbed;
        }

        /// <summary>Отмечает, что единица получила урон (сбрасывает счётчик «без урона»).</summary>
        public void MarkDamaged()
        {
            TimeSinceDamaged = 0f;
        }

        /// <summary>Оглушение: берётся большее из текущего и нового.</summary>
        public void ApplyStun(float duration)
        {
            if (duration > StunTimeLeft)
            {
                StunTimeLeft = duration;
            }
        }

        /// <summary>Замедление скорости атаки: берётся большая доля и большая длительность.</summary>
        public void ApplySlow(float fraction, float duration)
        {
            float clamped = EffectLimits.ClampPercent(fraction);
            if (duration <= 0f || clamped <= 0f)
            {
                return;
            }

            if (clamped > SlowFraction)
            {
                SlowFraction = clamped;
            }

            if (duration > SlowTimeLeft)
            {
                SlowTimeLeft = duration;
            }
        }

        /// <summary>Ускорение атаки стаком: каждый стак даёт долю, стаков не больше maxStacks, длительность обновляется.</summary>
        public void ApplyHaste(float percentPerStack, int maxStacks, float duration)
        {
            if (percentPerStack <= 0f || duration <= 0f)
            {
                return;
            }

            _hastePerStack = EffectLimits.ClampPercent(percentPerStack);
            _hasteStacks = Math.Min(_hasteStacks + 1, EffectLimits.ClampStacks(maxStacks));
            _hasteTimeLeft = duration;
        }

        /// <summary>Снижение регенерации: берётся большая доля, длительность обновляется.</summary>
        public void ApplyRegenReduction(float fraction, float duration)
        {
            if (fraction <= 0f || duration <= 0f)
            {
                return;
            }

            float clamped = fraction > 1f ? 1f : fraction;
            if (clamped > RegenReductionFraction)
            {
                RegenReductionFraction = clamped;
            }

            _regenReductionTimeLeft = Math.Max(duration, _regenReductionTimeLeft);
        }

        /// <summary>Снижение брони стаком: до maxStacks стаков, каждый — perStack брони, длительность обновляется.</summary>
        public void ApplyArmorShred(int perStack, int maxStacks, float duration)
        {
            if (perStack <= 0 || duration <= 0f)
            {
                return;
            }

            _shredPerStack = perStack;
            _shredStacks = Math.Min(_shredStacks + 1, EffectLimits.ClampStacks(maxStacks));
            _shredTimeLeft = duration;
        }

        /// <summary>Горение: не стакается, обновляет длительность и силу.</summary>
        public void ApplyBurn(int damagePerSecond, float duration, BattleUnit source)
        {
            _burn.Apply(damagePerSecond, duration, source);
        }

        /// <summary>Кровотечение: не стакается, обновляет длительность и силу.</summary>
        public void ApplyBleed(int damagePerSecond, float duration, BattleUnit source)
        {
            _bleed.Apply(damagePerSecond, duration, source);
        }

        /// <summary>Урон горения за шаг. Возвращает целое число ЗДР.</summary>
        public int ConsumeBurn(float deltaTime)
        {
            return _burn.Consume(deltaTime);
        }

        /// <summary>Урон кровотечения за шаг. Возвращает целое число ЗДР.</summary>
        public int ConsumeBleed(float deltaTime)
        {
            return _bleed.Consume(deltaTime);
        }

        /// <summary>Таймеры: щит, оглушение, замедление, ускорение, снижение брони и регенерации, время без урона.</summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            TimeSinceDamaged += deltaTime;

            if (StunTimeLeft > 0f)
            {
                StunTimeLeft = Math.Max(0f, StunTimeLeft - deltaTime);
            }

            if (SlowTimeLeft > 0f)
            {
                SlowTimeLeft -= deltaTime;
                if (SlowTimeLeft <= 0f)
                {
                    SlowTimeLeft = 0f;
                    SlowFraction = 0f;
                }
            }

            if (_hasteStacks > 0)
            {
                _hasteTimeLeft -= deltaTime;
                if (_hasteTimeLeft <= 0f)
                {
                    _hasteStacks = 0;
                    _hasteTimeLeft = 0f;
                }
            }

            if (_shredStacks > 0)
            {
                _shredTimeLeft -= deltaTime;
                if (_shredTimeLeft <= 0f)
                {
                    _shredStacks = 0;
                    _shredTimeLeft = 0f;
                }
            }

            if (RegenReductionFraction > 0f)
            {
                _regenReductionTimeLeft -= deltaTime;
                if (_regenReductionTimeLeft <= 0f)
                {
                    RegenReductionFraction = 0f;
                    _regenReductionTimeLeft = 0f;
                }
            }

            if (HpFloorTimeLeft > 0f)
            {
                HpFloorTimeLeft = Math.Max(0f, HpFloorTimeLeft - deltaTime);
            }

            if (AttackSpeedBuffFraction > 0f)
            {
                _speedBuffTimeLeft -= deltaTime;
                if (_speedBuffTimeLeft <= 0f)
                {
                    AttackSpeedBuffFraction = 0f;
                    _speedBuffTimeLeft = 0f;
                }
            }

            if (DamageTakenReductionFraction > 0f)
            {
                _takenReduceTimeLeft -= deltaTime;
                if (_takenReduceTimeLeft <= 0f)
                {
                    DamageTakenReductionFraction = 0f;
                    _takenReduceTimeLeft = 0f;
                }
            }

            if (_shield > 0)
            {
                _shieldTimeLeft -= deltaTime;
                if (_shieldTimeLeft <= 0f)
                {
                    _shield = 0;
                    _shieldTimeLeft = 0f;
                }
            }
        }

        /// <summary>Периодический урон (горение, кровотечение): не стакается, один источник на эффект.</summary>
        private sealed class DamageOverTime
        {
            private int _damagePerSecond;
            private float _timeLeft;
            private float _accumulator;

            public BattleUnit Source { get; private set; }

            public void Apply(int damagePerSecond, float duration, BattleUnit source)
            {
                if (damagePerSecond <= 0 || duration <= 0f)
                {
                    return;
                }

                if (_timeLeft <= 0f || damagePerSecond >= _damagePerSecond)
                {
                    _damagePerSecond = damagePerSecond;
                    Source = source;
                }

                if (duration > _timeLeft)
                {
                    _timeLeft = duration;
                }
            }

            public int Consume(float deltaTime)
            {
                if (_damagePerSecond <= 0 || _timeLeft <= 0f || deltaTime <= 0f)
                {
                    return 0;
                }

                float active = deltaTime < _timeLeft ? deltaTime : _timeLeft;
                _timeLeft -= active;
                _accumulator += _damagePerSecond * active;

                int whole = (int)_accumulator;
                _accumulator -= whole;

                if (_timeLeft <= 0f)
                {
                    _damagePerSecond = 0;
                    _timeLeft = 0f;
                    _accumulator = 0f;
                    Source = null;
                }

                return whole;
            }
        }
    }
}
