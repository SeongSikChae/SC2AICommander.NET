import ProductionTiming.Basic

namespace ProductionTiming

/-- `finish` is the first loop at which nothing is left to do. -/
def IsFinish (i : Item) (finish : Nat) : Prop :=
  i.loop < finish ∧
  i.done + workAfter i.spans i.loop (finish - 1 - i.loop) < i.total ∧
  i.total ≤ i.done + workAfter i.spans i.loop (finish - i.loop)

/-- Goes loop by loop from `loop`, where `done` is finished, for at most `fuel` loops. -/
def stepToFinish (spans : List Span) (total : Nat) : (fuel loop done : Nat) → Nat
  | 0, loop, _ => loop
  | fuel + 1, loop, done =>
    let next := done + speedAt spans (loop + 1)
    if total ≤ next then loop + 1 else stepToFinish spans total fuel (loop + 1) next

/-- After this loop the speed is normal. -/
def lastSpanEnd (spans : List Span) : Nat := spans.foldr (fun s rest => max s.last rest) 0

def finishLoop (i : Item) : Nat :=
  stepToFinish i.spans i.total (lastSpanEnd i.spans + i.total) i.loop i.done

theorem last_le_lastSpanEnd (spans : List Span) : ∀ s ∈ spans, s.last ≤ lastSpanEnd spans := by
  induction spans with
  | nil => simp
  | cons head rest ih =>
    intro s member
    simp only [lastSpanEnd, List.foldr_cons]
    rcases List.mem_cons.mp member with rfl | member
    · exact Nat.le_max_left _ _
    · exact Nat.le_trans (ih s member) (Nat.le_max_right _ _)

theorem speedAt_after_spans (spans : List Span) (loop : Nat) (h : lastSpanEnd spans < loop) :
    speedAt spans loop = normalSpeed := by
  unfold speedAt
  rw [List.find?_eq_none.mpr]
  intro s member
  have := last_le_lastSpanEnd spans s member
  simp only [Span.Covers, decide_eq_true_eq, not_and]
  omega

theorem le_workAfter (spans : List Span) (loop count : Nat) :
    count ≤ workAfter spans loop (lastSpanEnd spans + count) := by
  induction count with
  | zero => exact Nat.zero_le _
  | succ count ih =>
    rw [← Nat.add_assoc, workAfter, speedAt_after_spans spans _ (by omega)]
    simp only [normalSpeed]
    omega

theorem IsFinish.le_bound {i : Item} {finish : Nat} (h : IsFinish i finish) :
    finish ≤ i.loop + lastSpanEnd i.spans + i.total := by
  refine Nat.le_of_not_lt fun late => ?_
  have enough := le_workAfter i.spans i.loop i.total
  have more := workAfter_mono i.spans i.loop
    (show lastSpanEnd i.spans + i.total ≤ finish - 1 - i.loop by omega)
  have short := h.2.1
  omega

/-- A `finish` beyond the bound is turned down before any work is added up. -/
instance (i : Item) (finish : Nat) : Decidable (IsFinish i finish) :=
  if h : finish ≤ i.loop + lastSpanEnd i.spans + i.total then by unfold IsFinish; infer_instance
  else isFalse fun isFinish => h isFinish.le_bound

theorem stepToFinish_spec (spans : List Span) (total fuel loop done : Nat) (short : done < total)
    (enough : total ≤ done + workAfter spans loop fuel) :
    let finish := stepToFinish spans total fuel loop done
    loop < finish ∧
    done + workAfter spans loop (finish - 1 - loop) < total ∧
    total ≤ done + workAfter spans loop (finish - loop) := by
  induction fuel generalizing loop done with
  | zero => simp only [workAfter] at enough; omega
  | succ fuel ih =>
    simp only [stepToFinish]
    split
    · rename_i reached
      refine ⟨by omega, ?_, ?_⟩
      · simpa [workAfter] using short
      · simpa [workAfter] using reached
    · rename_i left
      rw [workAfter_succ] at enough
      obtain ⟨later, before, reached⟩ := ih (loop + 1) (done + speedAt spans (loop + 1)) (by omega) (by omega)
      generalize stepToFinish spans total fuel (loop + 1) (done + speedAt spans (loop + 1)) = finish at *
      refine ⟨by omega, ?_, ?_⟩
      · rw [show finish - 1 - loop = finish - 1 - (loop + 1) + 1 by omega, workAfter_succ]; omega
      · rw [show finish - loop = finish - (loop + 1) + 1 by omega, workAfter_succ]; omega

theorem isFinish_finishLoop (i : Item) : IsFinish i (finishLoop i) :=
  stepToFinish_spec i.spans i.total _ i.loop i.done i.unfinished
    (Nat.le_trans (le_workAfter i.spans i.loop i.total) (Nat.le_add_left _ _))

end ProductionTiming

open ProductionTiming in
theorem «R03-R1» : ∀ i : Item, IsFinish i (finishLoop i) := isFinish_finishLoop
