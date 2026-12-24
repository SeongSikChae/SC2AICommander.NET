namespace BuildingPlacement

/-- The cell with corners `(x, y)` and `(x + 1, y + 1)`. -/
structure Cell where
  x : Int
  y : Int
deriving DecidableEq

/-- A square building. The center `(x, y)` is in half cells, `size` is the side in cells. -/
structure Footprint where
  x : Int
  y : Int
  size : Nat
  positive : 0 < size
  aligned : (x - size) % 2 = 0 ∧ (y - size) % 2 = 0

/-- Whether the cell lies inside the square. -/
def Footprint.Covers (f : Footprint) (c : Cell) : Prop :=
  f.x - f.size ≤ 2 * c.x ∧ 2 * c.x + 2 ≤ f.x + f.size ∧
    f.y - f.size ≤ 2 * c.y ∧ 2 * c.y + 2 ≤ f.y + f.size

instance (f : Footprint) (c : Cell) : Decidable (f.Covers c) := by unfold Footprint.Covers; infer_instance

/-- One truth value per cell, row by row from `y = 0`, each row from `x = 0`. -/
structure Grid where
  width : Nat
  height : Nat
  cells : Array Bool
  sized : cells.size = width * height

/-- The value of the cell; false outside the grid. -/
def Grid.holds (g : Grid) (c : Cell) : Bool :=
  decide (0 ≤ c.x ∧ c.x < g.width ∧ 0 ≤ c.y ∧ c.y < g.height) &&
    g.cells.getD (c.y.toNat * g.width + c.x.toNat) false

def Grid.Contains (g : Grid) (f : Footprint) : Prop :=
  0 ≤ f.x - f.size ∧ f.x + f.size ≤ 2 * g.width ∧ 0 ≤ f.y - f.size ∧ f.y + f.size ≤ 2 * g.height

instance (g : Grid) (f : Footprint) : Decidable (g.Contains f) := by unfold Grid.Contains; infer_instance

/-- The whole numbers `n` with `0 ≤ n < limit` for which `[2n, 2n + 2]` lies in `[center - size, center + size]`. -/
def coveredWithin (center : Int) (size limit : Nat) : List Int :=
  let first := ((center - size + 1) / 2).toNat
  let stop := min ((center + size) / 2).toNat limit
  (List.range (stop - first)).map fun n => ((first + n : Nat) : Int)

theorem mem_coveredWithin (center : Int) (size limit : Nat) (n : Int) :
    n ∈ coveredWithin center size limit ↔
      center - size ≤ 2 * n ∧ 2 * n + 2 ≤ center + size ∧ 0 ≤ n ∧ n < limit := by
  simp only [coveredWithin, List.mem_map, List.mem_range]
  constructor
  · rintro ⟨k, before, rfl⟩; omega
  · intro h; exact ⟨n.toNat - ((center - size + 1) / 2).toNat, by omega, by omega⟩

/-- Whether every covered cell inside the grid satisfies `p`. -/
def Grid.allCovered (g : Grid) (f : Footprint) (p : Cell → Bool) : Bool :=
  (coveredWithin f.y f.size g.height).all fun y => (coveredWithin f.x f.size g.width).all fun x => p ⟨x, y⟩

theorem Grid.allCovered_iff (g : Grid) (f : Footprint) (p : Cell → Bool) :
    g.allCovered f p = true ↔
      ∀ c, f.Covers c → 0 ≤ c.x ∧ c.x < g.width ∧ 0 ≤ c.y ∧ c.y < g.height → p c = true := by
  simp only [Grid.allCovered, List.all_eq_true, mem_coveredWithin, Footprint.Covers]
  constructor
  · intro h c covers inside; exact h c.y (by omega) c.x (by omega)
  · intro h y hy x hx; exact h ⟨x, y⟩ (by simp only; omega) (by simp only; omega)

theorem Grid.inside_of_holds {g : Grid} {c : Cell} (h : g.holds c = true) :
    0 ≤ c.x ∧ c.x < g.width ∧ 0 ≤ c.y ∧ c.y < g.height := by
  simp only [Grid.holds, Bool.and_eq_true, decide_eq_true_eq] at h; exact h.1

/-- Looks only at cells inside the grid, however large the square is. -/
def Grid.holdsAll (g : Grid) (f : Footprint) : Bool := decide (g.Contains f) && g.allCovered f g.holds

theorem Grid.holdsAll_iff (g : Grid) (f : Footprint) :
    g.holdsAll f = true ↔ ∀ c, f.Covers c → g.holds c = true := by
  simp only [Grid.holdsAll, Bool.and_eq_true, decide_eq_true_eq, Grid.allCovered_iff]
  have positive := f.positive
  have aligned := f.aligned
  constructor
  · rintro ⟨inside, h⟩ c covers
    refine h c covers ?_
    simp only [Grid.Contains, Footprint.Covers] at inside covers
    omega
  · intro h
    refine ⟨?_, fun c covers _ => h c covers⟩
    have low := g.inside_of_holds (h ⟨(f.x - f.size) / 2, (f.y - f.size) / 2⟩
      (by simp only [Footprint.Covers]; omega))
    have high := g.inside_of_holds (h ⟨(f.x + f.size) / 2 - 1, (f.y + f.size) / 2 - 1⟩
      (by simp only [Footprint.Covers]; omega))
    simp only at low high
    simp only [Grid.Contains]
    omega

instance (g : Grid) (f : Footprint) : Decidable (∀ c, f.Covers c → g.holds c = true) :=
  decidable_of_iff _ (g.holdsAll_iff f)

end BuildingPlacement
