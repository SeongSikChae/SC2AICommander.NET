import Oracles.Wire
import Oracles.Generate

open BuildingPlacement

def main : List String → IO UInt32 := Conformance.oracleMain Wire.townHallCodec Generate.genTownHallSite IsClear
