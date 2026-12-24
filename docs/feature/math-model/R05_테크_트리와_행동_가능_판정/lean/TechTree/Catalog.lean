import TechTree.Basic

namespace TechTree

def terranUnits : List (Target × Method) := [
  (.unit 18, { source := 45 }), -- CommandCenter from SCV
  (.unit 19, { source := 45 }), -- SupplyDepot from SCV
  (.unit 20, { source := 45 }), -- Refinery from SCV
  (.unit 21, { source := 45, building := some 19 }), -- Barracks from SCV
  (.unit 22, { source := 45, building := some 18 }), -- EngineeringBay from SCV
  (.unit 23, { source := 45, building := some 22 }), -- MissileTurret from SCV
  (.unit 24, { source := 45, building := some 21 }), -- Bunker from SCV
  (.unit 25, { source := 45, building := some 22 }), -- SensorTower from SCV
  (.unit 26, { source := 45, building := some 21 }), -- GhostAcademy from SCV
  (.unit 27, { source := 45, building := some 21 }), -- Factory from SCV
  (.unit 28, { source := 45, building := some 27 }), -- Starport from SCV
  (.unit 29, { source := 45, building := some 27 }), -- Armory from SCV
  (.unit 30, { source := 45, building := some 28 }), -- FusionCore from SCV
  (.unit 33, { source := 27, techLab := true }), -- SiegeTank from Factory
  (.unit 35, { source := 28 }), -- VikingFighter from Starport
  (.unit 37, { source := 21, noAddOn := true, emptyQueue := true }), -- BarracksTechLab from Barracks
  (.unit 37, { source := 46, noAddOn := true, emptyQueue := true }), -- BarracksTechLab from BarracksFlying
  (.unit 38, { source := 21, noAddOn := true, emptyQueue := true }), -- BarracksReactor from Barracks
  (.unit 38, { source := 46, noAddOn := true, emptyQueue := true }), -- BarracksReactor from BarracksFlying
  (.unit 39, { source := 27, noAddOn := true, emptyQueue := true }), -- FactoryTechLab from Factory
  (.unit 39, { source := 43, noAddOn := true, emptyQueue := true }), -- FactoryTechLab from FactoryFlying
  (.unit 40, { source := 27, noAddOn := true, emptyQueue := true }), -- FactoryReactor from Factory
  (.unit 40, { source := 43, noAddOn := true, emptyQueue := true }), -- FactoryReactor from FactoryFlying
  (.unit 41, { source := 28, noAddOn := true, emptyQueue := true }), -- StarportTechLab from Starport
  (.unit 41, { source := 44, noAddOn := true, emptyQueue := true }), -- StarportTechLab from StarportFlying
  (.unit 42, { source := 28, noAddOn := true, emptyQueue := true }), -- StarportReactor from Starport
  (.unit 42, { source := 44, noAddOn := true, emptyQueue := true }), -- StarportReactor from StarportFlying
  (.unit 45, { source := 18 }), -- SCV from CommandCenter
  (.unit 45, { source := 130 }), -- SCV from PlanetaryFortress
  (.unit 45, { source := 132 }), -- SCV from OrbitalCommand
  (.unit 48, { source := 21 }), -- Marine from Barracks
  (.unit 49, { source := 21 }), -- Reaper from Barracks
  (.unit 50, { source := 21, building := some 26, techLab := true }), -- Ghost from Barracks
  (.unit 51, { source := 21, techLab := true }), -- Marauder from Barracks
  (.unit 52, { source := 27, building := some 29, techLab := true }), -- Thor from Factory
  (.unit 53, { source := 27 }), -- Hellion from Factory
  (.unit 53, { source := 484, consumes := true }), -- Hellion from HellionTank
  (.unit 54, { source := 28 }), -- Medivac from Starport
  (.unit 55, { source := 28, techLab := true }), -- Banshee from Starport
  (.unit 56, { source := 28, techLab := true }), -- Raven from Starport
  (.unit 57, { source := 28, building := some 30, techLab := true }), -- Battlecruiser from Starport
  (.unit 130, { source := 18, consumes := true, building := some 22, emptyQueue := true }), -- PlanetaryFortress from CommandCenter
  (.unit 132, { source := 18, consumes := true, building := some 21, emptyQueue := true }), -- OrbitalCommand from CommandCenter
  (.unit 484, { source := 27, building := some 29 }), -- HellionTank from Factory
  (.unit 484, { source := 53, consumes := true, building := some 29 }), -- HellionTank from Hellion
  (.unit 498, { source := 27 }), -- WidowMine from Factory
  (.unit 689, { source := 28 }), -- Liberator from Starport
  (.unit 692, { source := 27, techLab := true }) -- Cyclone from Factory
]

def terranUpgrades : List (Target × Method) := [
  (.upgrade 5, { source := 22, unique := true }), -- HiSecAutoTracking from EngineeringBay
  (.upgrade 6, { source := 22, unique := true }), -- TerranBuildingArmor from EngineeringBay
  (.upgrade 7, { source := 22, unique := true }), -- TerranInfantryWeaponsLevel1 from EngineeringBay
  (.upgrade 8, { source := 22, building := some 29, upgrade := some 7, unique := true }), -- TerranInfantryWeaponsLevel2 from EngineeringBay
  (.upgrade 9, { source := 22, building := some 29, upgrade := some 8, unique := true }), -- TerranInfantryWeaponsLevel3 from EngineeringBay
  (.upgrade 11, { source := 22, unique := true }), -- TerranInfantryArmorsLevel1 from EngineeringBay
  (.upgrade 12, { source := 22, building := some 29, upgrade := some 11, unique := true }), -- TerranInfantryArmorsLevel2 from EngineeringBay
  (.upgrade 13, { source := 22, building := some 29, upgrade := some 12, unique := true }), -- TerranInfantryArmorsLevel3 from EngineeringBay
  (.upgrade 15, { source := 37, unique := true }), -- Stimpack from BarracksTechLab
  (.upgrade 16, { source := 37, unique := true }), -- ShieldWall from BarracksTechLab
  (.upgrade 17, { source := 37, unique := true }), -- PunisherGrenades from BarracksTechLab
  (.upgrade 19, { source := 39, unique := true }), -- HighCapacityBarrels from FactoryTechLab
  (.upgrade 20, { source := 41, unique := true }), -- BansheeCloak from StarportTechLab
  (.upgrade 21, { source := 30, unique := true }), -- MedivacCaduceusReactor from FusionCore
  (.upgrade 25, { source := 26, unique := true }), -- PersonalCloaking from GhostAcademy
  (.upgrade 30, { source := 29, unique := true }), -- TerranVehicleWeaponsLevel1 from Armory
  (.upgrade 31, { source := 29, upgrade := some 30, unique := true }), -- TerranVehicleWeaponsLevel2 from Armory
  (.upgrade 32, { source := 29, upgrade := some 31, unique := true }), -- TerranVehicleWeaponsLevel3 from Armory
  (.upgrade 36, { source := 29, unique := true }), -- TerranShipWeaponsLevel1 from Armory
  (.upgrade 37, { source := 29, upgrade := some 36, unique := true }), -- TerranShipWeaponsLevel2 from Armory
  (.upgrade 38, { source := 29, upgrade := some 37, unique := true }), -- TerranShipWeaponsLevel3 from Armory
  (.upgrade 76, { source := 30, unique := true }), -- BattlecruiserEnableSpecializations from FusionCore
  (.upgrade 116, { source := 29, unique := true }), -- TerranVehicleAndShipArmorsLevel1 from Armory
  (.upgrade 117, { source := 29, upgrade := some 116, unique := true }), -- TerranVehicleAndShipArmorsLevel2 from Armory
  (.upgrade 118, { source := 29, upgrade := some 117, unique := true }), -- TerranVehicleAndShipArmorsLevel3 from Armory
  (.upgrade 122, { source := 39, building := some 29, unique := true }), -- DrillClaws from FactoryTechLab
  (.upgrade 136, { source := 41, unique := true }), -- BansheeSpeed from StarportTechLab
  (.upgrade 140, { source := 30, unique := true }), -- LiberatorAGRangeUpgrade from FusionCore
  (.upgrade 144, { source := 39, unique := true }), -- CycloneLockOnDamageUpgrade from FactoryTechLab
  (.upgrade 289, { source := 39, building := some 29, unique := true }), -- SmartServos from FactoryTechLab
  (.upgrade 300, { source := 41, unique := true }) -- InterferenceMatrix from StarportTechLab
]

def protossUnits : List (Target × Method) := [
  (.unit 4, { source := 71, building := some 70 }), -- Colossus from RoboticsFacility
  (.unit 10, { source := 59, building := some 64, unique := true }), -- Mothership from Nexus
  (.unit 59, { source := 84 }), -- Nexus from Probe
  (.unit 60, { source := 84 }), -- Pylon from Probe
  (.unit 61, { source := 84 }), -- Assimilator from Probe
  (.unit 62, { source := 84, building := some 59 }), -- Gateway from Probe
  (.unit 62, { source := 133, consumes := true, emptyQueue := true }), -- Gateway from WarpGate
  (.unit 63, { source := 84, building := some 59 }), -- Forge from Probe
  (.unit 64, { source := 84, building := some 67 }), -- FleetBeacon from Probe
  (.unit 65, { source := 84, building := some 72 }), -- TwilightCouncil from Probe
  (.unit 66, { source := 84, building := some 63 }), -- PhotonCannon from Probe
  (.unit 67, { source := 84, building := some 72 }), -- Stargate from Probe
  (.unit 68, { source := 84, building := some 65 }), -- TemplarArchive from Probe
  (.unit 69, { source := 84, building := some 65 }), -- DarkShrine from Probe
  (.unit 70, { source := 84, building := some 71 }), -- RoboticsBay from Probe
  (.unit 71, { source := 84, building := some 72 }), -- RoboticsFacility from Probe
  (.unit 72, { source := 84, building := some 62 }), -- CyberneticsCore from Probe
  (.unit 73, { source := 62 }), -- Zealot from Gateway
  (.unit 73, { source := 133 }), -- Zealot from WarpGate
  (.unit 74, { source := 62, building := some 72 }), -- Stalker from Gateway
  (.unit 74, { source := 133, building := some 72 }), -- Stalker from WarpGate
  (.unit 75, { source := 62, building := some 68 }), -- HighTemplar from Gateway
  (.unit 75, { source := 133, building := some 68 }), -- HighTemplar from WarpGate
  (.unit 76, { source := 62, building := some 69 }), -- DarkTemplar from Gateway
  (.unit 76, { source := 133, building := some 69 }), -- DarkTemplar from WarpGate
  (.unit 77, { source := 62, building := some 72 }), -- Sentry from Gateway
  (.unit 77, { source := 133, building := some 72 }), -- Sentry from WarpGate
  (.unit 78, { source := 67 }), -- Phoenix from Stargate
  (.unit 79, { source := 67, building := some 64 }), -- Carrier from Stargate
  (.unit 80, { source := 67 }), -- VoidRay from Stargate
  (.unit 81, { source := 71 }), -- WarpPrism from RoboticsFacility
  (.unit 82, { source := 71 }), -- Observer from RoboticsFacility
  (.unit 83, { source := 71 }), -- Immortal from RoboticsFacility
  (.unit 84, { source := 59 }), -- Probe from Nexus
  (.unit 133, { source := 62, consumes := true, upgrade := some 84, emptyQueue := true }), -- WarpGate from Gateway
  (.unit 311, { source := 62, building := some 72 }), -- Adept from Gateway
  (.unit 311, { source := 133, building := some 72 }), -- Adept from WarpGate
  (.unit 495, { source := 67 }), -- Oracle from Stargate
  (.unit 496, { source := 67, building := some 64 }), -- Tempest from Stargate
  (.unit 694, { source := 71, building := some 70 }), -- Disruptor from RoboticsFacility
  (.unit 1910, { source := 84, building := some 72 }) -- ShieldBattery from Probe
]

def protossUpgrades : List (Target × Method) := [
  (.upgrade 39, { source := 63, unique := true }), -- ProtossGroundWeaponsLevel1 from Forge
  (.upgrade 40, { source := 63, building := some 65, upgrade := some 39, unique := true }), -- ProtossGroundWeaponsLevel2 from Forge
  (.upgrade 41, { source := 63, building := some 65, upgrade := some 40, unique := true }), -- ProtossGroundWeaponsLevel3 from Forge
  (.upgrade 42, { source := 63, unique := true }), -- ProtossGroundArmorsLevel1 from Forge
  (.upgrade 43, { source := 63, building := some 65, upgrade := some 42, unique := true }), -- ProtossGroundArmorsLevel2 from Forge
  (.upgrade 44, { source := 63, building := some 65, upgrade := some 43, unique := true }), -- ProtossGroundArmorsLevel3 from Forge
  (.upgrade 45, { source := 63, unique := true }), -- ProtossShieldsLevel1 from Forge
  (.upgrade 46, { source := 63, building := some 65, upgrade := some 45, unique := true }), -- ProtossShieldsLevel2 from Forge
  (.upgrade 47, { source := 63, building := some 65, upgrade := some 46, unique := true }), -- ProtossShieldsLevel3 from Forge
  (.upgrade 48, { source := 70, unique := true }), -- ObserverGraviticBooster from RoboticsBay
  (.upgrade 49, { source := 70, unique := true }), -- GraviticDrive from RoboticsBay
  (.upgrade 50, { source := 70, unique := true }), -- ExtendedThermalLance from RoboticsBay
  (.upgrade 52, { source := 68, unique := true }), -- PsiStormTech from TemplarArchive
  (.upgrade 78, { source := 72, unique := true }), -- ProtossAirWeaponsLevel1 from CyberneticsCore
  (.upgrade 79, { source := 72, building := some 64, upgrade := some 78, unique := true }), -- ProtossAirWeaponsLevel2 from CyberneticsCore
  (.upgrade 80, { source := 72, building := some 64, upgrade := some 79, unique := true }), -- ProtossAirWeaponsLevel3 from CyberneticsCore
  (.upgrade 81, { source := 72, unique := true }), -- ProtossAirArmorsLevel1 from CyberneticsCore
  (.upgrade 82, { source := 72, building := some 64, upgrade := some 81, unique := true }), -- ProtossAirArmorsLevel2 from CyberneticsCore
  (.upgrade 83, { source := 72, building := some 64, upgrade := some 82, unique := true }), -- ProtossAirArmorsLevel3 from CyberneticsCore
  (.upgrade 84, { source := 72, unique := true }), -- WarpGateResearch from CyberneticsCore
  (.upgrade 86, { source := 65, unique := true }), -- Charge from TwilightCouncil
  (.upgrade 87, { source := 65, unique := true }), -- BlinkTech from TwilightCouncil
  (.upgrade 99, { source := 64, unique := true }), -- PhoenixRangeUpgrade from FleetBeacon
  (.upgrade 130, { source := 65, unique := true }), -- AdeptPiercingAttack from TwilightCouncil
  (.upgrade 141, { source := 69, unique := true }), -- DarkTemplarBlinkUpgrade from DarkShrine
  (.upgrade 288, { source := 64, unique := true }), -- VoidRaySpeedUpgrade from FleetBeacon
  (.upgrade 297, { source := 64, unique := true }) -- TempestGroundAttackUpgrade from FleetBeacon
]

def zergUnits : List (Target × Method) := [
  (.unit 9, { source := 105, consumes := true, building := some 96 }), -- Baneling from Zergling
  (.unit 86, { source := 104, consumes := true }), -- Hatchery from Drone
  (.unit 88, { source := 104, consumes := true }), -- Extractor from Drone
  (.unit 89, { source := 104, consumes := true, building := some 86 }), -- SpawningPool from Drone
  (.unit 90, { source := 104, consumes := true, building := some 86 }), -- EvolutionChamber from Drone
  (.unit 91, { source := 104, consumes := true, building := some 100 }), -- HydraliskDen from Drone
  (.unit 92, { source := 104, consumes := true, building := some 100 }), -- Spire from Drone
  (.unit 93, { source := 104, consumes := true, building := some 101 }), -- UltraliskCavern from Drone
  (.unit 94, { source := 104, consumes := true, building := some 100 }), -- InfestationPit from Drone
  (.unit 95, { source := 104, consumes := true, building := some 100 }), -- NydusNetwork from Drone
  (.unit 96, { source := 104, consumes := true, building := some 89 }), -- BanelingNest from Drone
  (.unit 97, { source := 104, consumes := true, building := some 89 }), -- RoachWarren from Drone
  (.unit 98, { source := 104, consumes := true, building := some 89 }), -- SpineCrawler from Drone
  (.unit 99, { source := 104, consumes := true, building := some 89 }), -- SporeCrawler from Drone
  (.unit 100, { source := 86, consumes := true, building := some 89, emptyQueue := true }), -- Lair from Hatchery
  (.unit 101, { source := 100, consumes := true, building := some 94, emptyQueue := true }), -- Hive from Lair
  (.unit 102, { source := 92, consumes := true, building := some 101, emptyQueue := true }), -- GreaterSpire from Spire
  (.unit 104, { source := 151, consumes := true }), -- Drone from Larva
  (.unit 105, { source := 151, count := 2, consumes := true, building := some 89 }), -- Zergling from Larva
  (.unit 106, { source := 151, consumes := true }), -- Overlord from Larva
  (.unit 107, { source := 151, consumes := true, building := some 91 }), -- Hydralisk from Larva
  (.unit 108, { source := 151, consumes := true, building := some 92 }), -- Mutalisk from Larva
  (.unit 109, { source := 151, consumes := true, building := some 93 }), -- Ultralisk from Larva
  (.unit 110, { source := 151, consumes := true, building := some 97 }), -- Roach from Larva
  (.unit 111, { source := 151, consumes := true, building := some 94 }), -- Infestor from Larva
  (.unit 112, { source := 151, consumes := true, building := some 92 }), -- Corruptor from Larva
  (.unit 114, { source := 112, consumes := true, building := some 102 }), -- BroodLord from Corruptor
  (.unit 126, { source := 86, building := some 89 }), -- Queen from Hatchery
  (.unit 126, { source := 100, building := some 89 }), -- Queen from Lair
  (.unit 126, { source := 101, building := some 89 }), -- Queen from Hive
  (.unit 129, { source := 106, consumes := true, building := some 100 }), -- Overseer from Overlord
  (.unit 129, { source := 893, consumes := true, building := some 100 }), -- Overseer from OverlordTransport
  (.unit 142, { source := 95 }), -- NydusCanal from NydusNetwork
  (.unit 494, { source := 151, consumes := true, building := some 94 }), -- SwarmHostMP from Larva
  (.unit 499, { source := 151, consumes := true, building := some 101 }), -- Viper from Larva
  (.unit 502, { source := 107, consumes := true, building := some 504 }), -- LurkerMP from Hydralisk
  (.unit 504, { source := 104, consumes := true, building := some 91 }), -- LurkerDenMP from Drone
  (.unit 688, { source := 110, consumes := true, building := some 97 }), -- Ravager from Roach
  (.unit 893, { source := 106, consumes := true, building := some 100 }) -- OverlordTransport from Overlord
]

def zergUpgrades : List (Target × Method) := [
  (.upgrade 2, { source := 97, building := some 100, unique := true }), -- GlialReconstitution from RoachWarren
  (.upgrade 3, { source := 97, building := some 100, unique := true }), -- TunnelingClaws from RoachWarren
  (.upgrade 4, { source := 93, unique := true }), -- ChitinousPlating from UltraliskCavern
  (.upgrade 53, { source := 90, unique := true }), -- ZergMeleeWeaponsLevel1 from EvolutionChamber
  (.upgrade 54, { source := 90, building := some 100, upgrade := some 53, unique := true }), -- ZergMeleeWeaponsLevel2 from EvolutionChamber
  (.upgrade 55, { source := 90, building := some 101, upgrade := some 54, unique := true }), -- ZergMeleeWeaponsLevel3 from EvolutionChamber
  (.upgrade 56, { source := 90, unique := true }), -- ZergGroundArmorsLevel1 from EvolutionChamber
  (.upgrade 57, { source := 90, building := some 100, upgrade := some 56, unique := true }), -- ZergGroundArmorsLevel2 from EvolutionChamber
  (.upgrade 58, { source := 90, building := some 101, upgrade := some 57, unique := true }), -- ZergGroundArmorsLevel3 from EvolutionChamber
  (.upgrade 59, { source := 90, unique := true }), -- ZergMissileWeaponsLevel1 from EvolutionChamber
  (.upgrade 60, { source := 90, building := some 100, upgrade := some 59, unique := true }), -- ZergMissileWeaponsLevel2 from EvolutionChamber
  (.upgrade 61, { source := 90, building := some 101, upgrade := some 60, unique := true }), -- ZergMissileWeaponsLevel3 from EvolutionChamber
  (.upgrade 62, { source := 86, unique := true }), -- overlordspeed from Hatchery
  (.upgrade 62, { source := 100, unique := true }), -- overlordspeed from Lair
  (.upgrade 62, { source := 101, unique := true }), -- overlordspeed from Hive
  (.upgrade 64, { source := 86, unique := true }), -- Burrow from Hatchery
  (.upgrade 64, { source := 100, unique := true }), -- Burrow from Lair
  (.upgrade 64, { source := 101, unique := true }), -- Burrow from Hive
  (.upgrade 65, { source := 89, building := some 101, unique := true }), -- zerglingattackspeed from SpawningPool
  (.upgrade 66, { source := 89, unique := true }), -- zerglingmovementspeed from SpawningPool
  (.upgrade 68, { source := 92, unique := true }), -- ZergFlyerWeaponsLevel1 from Spire
  (.upgrade 68, { source := 102, unique := true }), -- ZergFlyerWeaponsLevel1 from GreaterSpire
  (.upgrade 69, { source := 92, building := some 100, upgrade := some 68, unique := true }), -- ZergFlyerWeaponsLevel2 from Spire
  (.upgrade 69, { source := 102, building := some 100, upgrade := some 68, unique := true }), -- ZergFlyerWeaponsLevel2 from GreaterSpire
  (.upgrade 70, { source := 92, building := some 101, upgrade := some 69, unique := true }), -- ZergFlyerWeaponsLevel3 from Spire
  (.upgrade 70, { source := 102, building := some 101, upgrade := some 69, unique := true }), -- ZergFlyerWeaponsLevel3 from GreaterSpire
  (.upgrade 71, { source := 92, unique := true }), -- ZergFlyerArmorsLevel1 from Spire
  (.upgrade 71, { source := 102, unique := true }), -- ZergFlyerArmorsLevel1 from GreaterSpire
  (.upgrade 72, { source := 92, building := some 100, upgrade := some 71, unique := true }), -- ZergFlyerArmorsLevel2 from Spire
  (.upgrade 72, { source := 102, building := some 100, upgrade := some 71, unique := true }), -- ZergFlyerArmorsLevel2 from GreaterSpire
  (.upgrade 73, { source := 92, building := some 101, upgrade := some 72, unique := true }), -- ZergFlyerArmorsLevel3 from Spire
  (.upgrade 73, { source := 102, building := some 101, upgrade := some 72, unique := true }), -- ZergFlyerArmorsLevel3 from GreaterSpire
  (.upgrade 75, { source := 96, building := some 100, unique := true }), -- CentrificalHooks from BanelingNest
  (.upgrade 88, { source := 93, unique := true }), -- AnabolicSynthesis from UltraliskCavern
  (.upgrade 101, { source := 94, unique := true }), -- NeuralParasite from InfestationPit
  (.upgrade 127, { source := 504, building := some 101, unique := true }), -- LurkerRange from LurkerDenMP
  (.upgrade 134, { source := 91, unique := true }), -- EvolveGroovedSpines from HydraliskDen
  (.upgrade 135, { source := 91, unique := true }), -- EvolveMuscularAugments from HydraliskDen
  (.upgrade 293, { source := 504, building := some 101, unique := true }), -- DiggingClaws from LurkerDenMP
  (.upgrade 298, { source := 91, building := some 101, unique := true }) -- Frenzy from HydraliskDen
]

/-- Every way to order something, in SC2 build 97563. -/
def catalog : List (Target × Method) :=
  terranUnits ++ terranUpgrades ++ protossUnits ++ protossUpgrades ++ zergUnits ++ zergUpgrades

/-- `(kind, needed)`: a structure of `kind` counts where `needed` is asked for. -/
def substitutes : List (Nat × Nat) := [
  (36, 18), -- CommandCenterFlying for CommandCenter
  (43, 27), -- FactoryFlying for Factory
  (44, 28), -- StarportFlying for Starport
  (46, 21), -- BarracksFlying for Barracks
  (47, 19), -- SupplyDepotLowered for SupplyDepot
  (100, 86), -- Lair for Hatchery
  (101, 86), -- Hive for Hatchery
  (101, 100), -- Hive for Lair
  (102, 92), -- GreaterSpire for Spire
  (130, 18), -- PlanetaryFortress for CommandCenter
  (132, 18), -- OrbitalCommand for CommandCenter
  (133, 62), -- WarpGate for Gateway
  (134, 18) -- OrbitalCommandFlying for CommandCenter
]

end TechTree
