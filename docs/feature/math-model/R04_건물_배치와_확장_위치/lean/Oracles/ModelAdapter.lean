import Oracles.Wire

open BuildingPlacement

def runModel {I O : Type} (codec : Conformance.Codec I O) (model : I → O) (showOutput : O → String)
    (inFile outFile : String) : IO UInt32 := do
  try
    let mut text := ""
    for line in ← IO.FS.lines inFile do
      match codec.parseInput line with
      | some x => text := text ++ showOutput (model x) ++ "\n"
      | none =>
        IO.eprintln s!"cannot be parsed: {line}"
        return 2
    IO.FS.writeFile outFile text
    return 0
  catch e =>
    IO.eprintln s!"failed: {e}"
    return 2

/-- Runs the model where an implementation would run: `<requirement> <input-file> <output-file>`. -/
def main : List String → IO UInt32
  | ["R04-R1", i, o] => runModel Wire.occupiedCodec occupied (Wire.showList Wire.showCell) i o
  | ["R04-R2", i, o] => runModel Wire.roomCodec isRoomy toString i o
  | ["R04-R3", i, o] => runModel Wire.creepCodec allowsCreep toString i o
  | ["R04-R4", i, o] => runModel Wire.powerCodec isPowered toString i o
  | ["R04-R5", i, o] => runModel Wire.townHallCodec isClear toString i o
  | ["R04-R6", i, o] => runModel Wire.expansionCodec expansions (Wire.showList Wire.showPlace) i o
  | _ => do
    IO.eprintln "usage: <requirement> <input-file> <output-file>"
    return 2
