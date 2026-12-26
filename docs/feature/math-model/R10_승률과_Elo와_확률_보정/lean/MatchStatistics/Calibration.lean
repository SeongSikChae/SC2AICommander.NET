import MatchStatistics.Basic

namespace MatchStatistics

/-- The predicted probability of a win and what became of the game. -/
structure Prediction where
  probability : Rat
  outcome : Outcome
  probability_nonneg : 0 ≤ probability
  probability_le_one : probability ≤ 1

structure Means where
  predicted : Rat
  actual : Rat

/-- `means` is `none` for a bin without predictions. -/
structure Bin where
  count : Nat
  means : Option Means

structure Calibration where
  bins : List Bin
  error : Option Rat

def binCount : Nat := 10

/-- A bin holds its left end but not its right one. The last bin holds 1 too. -/
def InBin (index : Nat) (probability : Rat) : Prop :=
  (index : Rat) / 10 ≤ probability ∧
    (probability < ((index + 1 : Nat) : Rat) / 10 ∨ (index = 9 ∧ probability = 1))

instance (index : Nat) (probability : Rat) : Decidable (InBin index probability) := by unfold InBin; infer_instance

def members (predictions : List Prediction) (index : Nat) : List Prediction :=
  predictions.filter fun p => decide (InBin index p.probability)

def total (f : Prediction → Rat) : List Prediction → Rat
  | [] => 0
  | p :: rest => f p + total f rest

def IsMean (value sum : Rat) (count : Nat) : Prop :=
  value * count - sum ≤ tolerance * count ∧ sum - value * count ≤ tolerance * count

instance (value sum : Rat) (count : Nat) : Decidable (IsMean value sum count) := by unfold IsMean; infer_instance

def IsBin (inside : List Prediction) (bin : Bin) : Prop :=
  bin.count = inside.length ∧
    match bin.means with
    | none => inside.length = 0
    | some m =>
      0 < inside.length ∧ IsMean m.predicted (total (·.probability) inside) inside.length ∧
        IsMean m.actual (total (·.outcome.score) inside) inside.length

instance (inside : List Prediction) (bin : Bin) : Decidable (IsBin inside bin) := by
  unfold IsBin
  cases bin.means <;> infer_instance

/-- The distance between the mean probability and the mean score of a bin, times its number of predictions. -/
def deviation (inside : List Prediction) : Rat :=
  let difference := total (·.probability) inside - total (·.outcome.score) inside
  if 0 ≤ difference then difference else -difference

def deviations (predictions : List Prediction) : Nat → Rat
  | 0 => 0
  | n + 1 => deviations predictions n + deviation (members predictions n)

def IsCalibration (predictions : List Prediction) (out : Calibration) : Prop :=
  out.bins.length = binCount ∧
    (∀ index ∈ List.range binCount, ∃ bin ∈ out.bins[index]?, IsBin (members predictions index) bin) ∧
    match out.error with
    | none => predictions.length = 0
    | some error => 0 < predictions.length ∧ IsMean error (deviations predictions binCount) predictions.length

instance (inside : List Prediction) (found : Option Bin) : Decidable (∃ bin ∈ found, IsBin inside bin) :=
  match found with
  | none => isFalse (by simp)
  | some bin => decidable_of_iff (IsBin inside bin) (by simp)

instance (predictions : List Prediction) (out : Calibration) : Decidable (IsCalibration predictions out) := by
  unfold IsCalibration
  cases out.error <;> infer_instance

def binOf (probability : Rat) : Nat := min 9 (probability * 10).floor.toNat

def meansOf (inside : List Prediction) : Option Means :=
  if inside.length = 0 then none
  else some ⟨total (·.probability) inside / inside.length, total (·.outcome.score) inside / inside.length⟩

def calibration (predictions : List Prediction) : Calibration :=
  let groups := (List.range binCount).map fun index => predictions.filter fun p => binOf p.probability = index
  { bins := groups.map fun inside => ⟨inside.length, meansOf inside⟩
    error := if predictions.length = 0 then none
      else some ((groups.map deviation).foldl (· + ·) 0 / predictions.length) }

theorem inBin_iff (index : Nat) (probability : Rat) (h0 : 0 ≤ probability) (h1 : probability ≤ 1) (hi : index < 10) :
    InBin index probability ↔ binOf probability = index := by
  have a := Rat.floor_le (probability * 10)
  have b := Rat.lt_floor (x := probability * 10)
  have n : 0 ≤ (probability * 10).floor := Rat.le_floor_iff.mpr (by grind)
  have m : (probability * 10).floor ≤ 10 := by
    have : ((probability * 10).floor : Rat) ≤ (10 : Int) := by grind
    exact Rat.intCast_le_intCast.mp this
  unfold InBin binOf
  generalize (probability * 10).floor = f at *
  obtain ⟨k, rfl⟩ : ∃ k : Nat, f = k := ⟨f.toNat, by omega⟩
  simp only [Int.toNat_natCast, Rat.intCast_natCast] at *
  have e1 : (index : Rat) / 10 ≤ probability ↔ (index : Rat) ≤ probability * 10 := by
    rw [Rat.div_def]; constructor <;> intro h <;> grind
  have e2 : probability < ((index + 1 : Nat) : Rat) / 10 ↔ probability * 10 < ((index + 1 : Nat) : Rat) := by
    rw [Rat.div_def]; constructor <;> intro h <;> grind
  have lower (h : (index : Rat) ≤ probability * 10) : index ≤ k := by
    have : (index : Rat) < ((k + 1 : Nat) : Rat) := by rw [Rat.natCast_add]; grind
    have := Rat.natCast_lt_natCast.mp this
    omega
  have upper (h : probability * 10 < ((index + 1 : Nat) : Rat)) : k ≤ index := by
    have : (k : Rat) < ((index + 1 : Nat) : Rat) := by grind
    have := Rat.natCast_lt_natCast.mp this
    omega
  rw [e1, e2]
  constructor
  · intro ⟨x, y⟩
    have := lower x
    rcases y with y | ⟨y, _⟩
    · have := upper y; omega
    · omega
  · intro h
    have l : index ≤ k := by omega
    refine ⟨Rat.le_trans (Rat.natCast_le_natCast.mpr l) a, ?_⟩
    by_cases c : k = 10
    · subst c
      have : probability = 1 := by
        have : ((10 : Nat) : Rat) = 10 := rfl
        grind
      exact .inr ⟨by omega, this⟩
    · left
      have : index = k := by omega
      rw [this, Rat.natCast_add]
      grind

theorem members_eq (predictions : List Prediction) (index : Nat) (hi : index < 10) :
    (predictions.filter fun p => binOf p.probability = index) = members predictions index := by
  unfold members
  refine List.filter_congr fun p _ => ?_
  have := inBin_iff index p.probability p.probability_nonneg p.probability_le_one hi
  simp [this]

theorem isMean_of_div (sum : Rat) (count : Nat) (h : 0 < count) : IsMean (sum / count) sum count := by
  have p : (0 : Rat) < count := Rat.natCast_pos.mpr h
  have e : sum / count * count = sum := by
    rw [Rat.div_def, Rat.mul_assoc, Rat.inv_mul_cancel _ (by grind), Rat.mul_one]
  have t := Rat.mul_nonneg tolerance_nonneg (Rat.le_of_lt p)
  unfold IsMean
  rw [e]
  constructor <;> grind

theorem calibration_groups (predictions : List Prediction) :
    ((List.range binCount).map fun index => predictions.filter fun p => binOf p.probability = index) =
      (List.range binCount).map (members predictions) :=
  List.map_congr_left fun i h => members_eq predictions i (by simpa [binCount] using h)

theorem calibration_sum (predictions : List Prediction) :
    (((List.range binCount).map fun index => predictions.filter fun p => binOf p.probability = index).map
      deviation).foldl (· + ·) 0 = deviations predictions binCount := by
  have r : List.range binCount = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9] := rfl
  rw [calibration_groups, r]
  simp only [binCount, deviations, List.map_cons, List.map_nil, List.foldl_cons, List.foldl_nil]

/-- Every prediction is in exactly one bin. -/
theorem members_length (predictions : List Prediction) :
    ((List.range binCount).map fun index => (members predictions index).length).sum = predictions.length := by
  induction predictions with
  | nil => rfl
  | cons p rest ih =>
    have key (index : Nat) (hi : index < 10) : (members (p :: rest) index).length =
        (members rest index).length + if binOf p.probability = index then 1 else 0 := by
      have := inBin_iff index p.probability p.probability_nonneg p.probability_le_one hi
      unfold members
      by_cases c : InBin index p.probability
      · simp [c, this.mp c]
      · simp [c, mt this.mpr c]
    have b : binOf p.probability < 10 := by unfold binOf; omega
    have r : List.range binCount = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9] := rfl
    simp only [r, List.map_cons, List.map_nil, List.sum_cons, List.sum_nil, List.length_cons] at *
    rw [key 0, key 1, key 2, key 3, key 4, key 5, key 6, key 7, key 8, key 9] <;> try omega
    generalize binOf p.probability = i at *
    have : i = 0 ∨ i = 1 ∨ i = 2 ∨ i = 3 ∨ i = 4 ∨ i = 5 ∨ i = 6 ∨ i = 7 ∨ i = 8 ∨ i = 9 := by omega
    rcases this with h | h | h | h | h | h | h | h | h | h <;> subst h <;> simp <;> omega

theorem deviation_range (inside : List Prediction) : 0 ≤ deviation inside ∧ deviation inside ≤ inside.length := by
  have key : 0 ≤ total (·.probability) inside ∧ total (·.probability) inside ≤ inside.length ∧
      0 ≤ total (·.outcome.score) inside ∧ total (·.outcome.score) inside ≤ inside.length := by
    induction inside with
    | nil => simp [total]
    | cons p rest ih =>
      have a := p.probability_nonneg
      have b := p.probability_le_one
      have c := p.outcome.score_range
      simp only [total, List.length_cons, Rat.natCast_add]
      refine ⟨by grind, by grind, by grind, by grind⟩
  simp only [deviation]
  split <;> constructor <;> grind

/-- The sum of the bin deviations, not yet divided by the number of predictions, is between 0 and that number. -/
theorem deviations_range (predictions : List Prediction) :
    0 ≤ deviations predictions binCount ∧ deviations predictions binCount ≤ predictions.length := by
  have s : ((predictions.length : Nat) : Rat) =
      (((List.range binCount).map fun index => (members predictions index).length).sum : Nat) := by
    rw [members_length]
  have r : List.range binCount = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9] := rfl
  have d (i : Nat) := deviation_range (members predictions i)
  rw [s, r]
  simp only [binCount, deviations, List.map_cons, List.map_nil, List.sum_cons, List.sum_nil, Rat.natCast_add]
  have := d 0; have := d 1; have := d 2; have := d 3; have := d 4
  have := d 5; have := d 6; have := d 7; have := d 8; have := d 9
  constructor <;> grind

theorem calibration_error_range (predictions : List Prediction) (error : Rat)
    (h : (calibration predictions).error = some error) : 0 ≤ error ∧ error ≤ 1 := by
  have d := deviations_range predictions
  unfold calibration at h
  simp only at h
  split at h
  · contradiction
  · rename_i n
    cases h
    have p : (0 : Rat) < predictions.length := Rat.natCast_pos.mpr (by omega)
    rw [calibration_sum]
    have e : deviations predictions binCount / predictions.length * predictions.length = deviations predictions binCount := by
      rw [Rat.div_def, Rat.mul_assoc, Rat.inv_mul_cancel _ (by grind), Rat.mul_one]
    constructor
    · exact Rat.le_of_mul_le_mul_right (c := predictions.length) (by grind) p
    · exact Rat.le_of_mul_le_mul_right (c := predictions.length) (by grind) p

end MatchStatistics

open MatchStatistics in
theorem «R10-R6» : ∀ predictions : List Prediction, IsCalibration predictions (calibration predictions) := by
  intro predictions
  unfold calibration IsCalibration
  simp only [calibration_sum]
  simp only [calibration_groups]
  refine ⟨by simp, ?_, ?_⟩
  · intro index hi
    refine ⟨⟨(members predictions index).length, meansOf (members predictions index)⟩, ?_, rfl, ?_⟩
    · simp only [List.mem_range] at hi
      simp [hi]
    · unfold meansOf
      split
      · rename_i q; split at q
        · assumption
        · contradiction
      · rename_i q; split at q
        · contradiction
        · cases q
          exact ⟨by omega, isMean_of_div _ _ (by omega), isMean_of_div _ _ (by omega)⟩
  · split
    · rename_i q; split at q
      · assumption
      · contradiction
    · rename_i q; split at q
      · contradiction
      · cases q
        exact ⟨by omega, isMean_of_div _ _ (by omega)⟩
