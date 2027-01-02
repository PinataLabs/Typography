// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Threading;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// The idle shape plans of a font. A call takes a plan out and puts it back when it has shaped the text, so that two
/// threads never use one plan. A call that throws does not put its plans back.
/// </summary>
internal sealed class ShapePlanPool
{
    private const int Size = 16;

    // Text with many different features, languages and scripts would replace plans all the time and seldom find one.
    private const int ReturnsPerReplacement = 16;

    private readonly ShapePlan?[] plans = new ShapePlan?[Size];

    // Two threads can count as one, which only delays a replacement.
    private int returnsWhenFull;

    // Threads start at different places, so that they seldom compete for a plan.
    private static int Start => Environment.CurrentManagedThreadId;

    /// <summary>
    /// Takes the plan of a run out of the pool.
    /// </summary>
    /// <param name="script">The script of the run.</param>
    /// <param name="direction">The direction of the run.</param>
    /// <param name="isUpright">Whether the glyphs of the run are upright in vertical text.</param>
    /// <param name="context">The shaping context of the run.</param>
    /// <returns>The plan, or <see langword="null"/> if the pool has none for the run.</returns>
    public ShapePlan? Take(ScriptClass script, TextDirection direction, bool isUpright, ShapingContext context)
    {
        int start = Start;
        for (int i = 0; i < Size; i++)
        {
            ref ShapePlan? place = ref this.plans[(start + i) % Size];
            ShapePlan? plan = Volatile.Read(ref place);
            if (plan?.IsFor(script, direction, isUpright, context) == true && Interlocked.CompareExchange(ref place, null, plan) == plan)
            {
                return plan;
            }
        }

        return null;
    }

    /// <summary>
    /// Puts a plan in the pool. A full pool keeps one in 16.
    /// </summary>
    /// <param name="plan">The plan, which the caller no longer uses.</param>
    public void Return(ShapePlan plan)
    {
        int start = Start;
        for (int i = 0; i < Size; i++)
        {
            ref ShapePlan? place = ref this.plans[(start + i) % Size];
            if (Volatile.Read(ref place) is null && Interlocked.CompareExchange(ref place, plan, null) is null)
            {
                return;
            }
        }

        int returns = ++this.returnsWhenFull;
        if (returns % ReturnsPerReplacement == 0)
        {
            Volatile.Write(ref this.plans[(uint)(returns / ReturnsPerReplacement) % Size], plan);
        }
    }
}
