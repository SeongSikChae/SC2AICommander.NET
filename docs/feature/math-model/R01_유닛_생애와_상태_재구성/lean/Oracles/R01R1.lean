import UnitLifecycle.StateAt
import Oracles.Wire
import Oracles.Generate

open UnitLifecycle

def main : List String → IO UInt32 := Conformance.oracleMain Wire.stateAtCodec Generate.genQuery IsStateAt
