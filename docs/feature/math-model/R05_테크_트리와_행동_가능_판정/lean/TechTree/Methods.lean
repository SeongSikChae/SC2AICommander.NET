import TechTree.Catalog

namespace TechTree

/-- `out` lists the methods that the catalog has for the target, each once, in any order. -/
def AreMethods (t : Target) (out : List Method) : Prop := out.Nodup ∧ ∀ m, m ∈ out ↔ (t, m) ∈ catalog

def methods (t : Target) : List Method := (catalog.filter fun row => row.1 = t).map (·.2)

theorem mem_methods (t : Target) (m : Method) : m ∈ methods t ↔ (t, m) ∈ catalog := by
  simp only [methods, List.mem_map, List.mem_filter, decide_eq_true_eq]
  constructor
  · rintro ⟨⟨_, _⟩, ⟨member, rfl⟩, rfl⟩; exact member
  · intro member; exact ⟨(t, m), ⟨member, rfl⟩, rfl⟩

theorem nodup_catalog : catalog.Nodup := by decide +kernel

theorem nodup_methods (t : Target) : (methods t).Nodup := by
  unfold methods List.Nodup
  rw [List.pairwise_map]
  refine (List.Pairwise.sublist List.filter_sublist nodup_catalog).imp_of_mem ?_
  intro a b ha hb different same
  simp only [List.mem_filter, decide_eq_true_eq] at ha hb
  exact different (Prod.ext (ha.2.trans hb.2.symm) same)

theorem areMethods_iff (t : Target) (out : List Method) : out.Perm (methods t) ↔ AreMethods t out := by
  constructor
  · intro same
    exact ⟨same.nodup_iff.mpr (nodup_methods t), fun m => same.mem_iff.trans (mem_methods t m)⟩
  · rintro ⟨nodup, same⟩
    exact (List.perm_ext_iff_of_nodup nodup (nodup_methods t)).mpr fun m => (same m).trans (mem_methods t m).symm

instance (t : Target) (out : List Method) : Decidable (AreMethods t out) := decidable_of_iff _ (areMethods_iff t out)

end TechTree

open TechTree in
theorem «R05-R1» : ∀ t : Target, AreMethods t (methods t) := fun t => ⟨nodup_methods t, mem_methods t⟩
