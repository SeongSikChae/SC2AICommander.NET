import Oracles.Wire
import Oracles.Generate

open TechTree

def main : List String → IO UInt32 := Conformance.oracleMain Wire.takersCodec Generate.genSituation AreTakers
