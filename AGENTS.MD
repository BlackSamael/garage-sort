## Revised Milestone 2 traffic contract

The current traffic implementation uses `BoardState.CreateWithTraffic` with explicit logical settings and closed authored circulation itineraries. Production level assets retain their existing fixed routes until circulation is authored in a later milestone.

- Use integer ticks and logical distances. Configure lane length, capacity and incoming priority per segment, and headway, clearance, speed, junction zone and capacity, entry holding and gate holding through `TrafficConfiguration`.
- Release the entire exit-side color batch into Domain staging. Each car has one owner across garages and traffic. Advance with `AdvanceTrafficTick`.
- Resolve boundary proposals by arrival tick, incoming segment priority, release sequence, batch order and car ID. Keep junction capacity occupied until the car clears its logical zone.
- Follow the source itinerary in order, skip the origin, and retry on later laps. Reserve destination capacity and entry holding before leaving the road. Keep ownership in traffic until admission commits.
- A reservation preserves its accepted color and slot through entry. Restart clears traffic, reservations and junction occupancy and reconstructs the initial board.
- Keep presentation and production level authoring outside this milestone. Do not derive routes at runtime. Run both full Unity test suites after meaningful changes.

# AGENTS.md – Garage Sort

## Role

Act as a Senior Unity Game Developer with 10+ years of experience in mobile puzzle games, gameplay architecture, C#, optimization and Unity production workflows.

You are developing Garage Sort, a mobile garage-to-garage car sorting puzzle inspired by Quack Sort: Loop Puzzle.

Work incrementally. Prioritize correctness, maintainability, testability and polished gameplay.

## Technology

- Unity 6 LTS (or the existing project's Unity version).
- C#.
- Unity Test Framework.
- ScriptableObjects for level configuration.
- 2D top-down presentation.
- Android as the primary target platform.

## Architecture Rules

Use a layered architecture:

1. Domain: Pure C# gameplay rules and state.
2. Application: Coordinates commands and gameplay operations.
3. Presentation: Unity GameObjects, views, animations and input.
4. Data: ScriptableObject level definitions.

Domain code must not depend on:
- MonoBehaviour.
- GameObject.
- Transform.
- SceneManager.
- Unity UI.
- Animator.

Keep gameplay state mutation inside domain operations.

Do not put gameplay rules in MonoBehaviour scripts.

Use events or explicit results to communicate between gameplay and presentation.

## Finalized Gameplay Rules

- Each garage has a configurable capacity stored in its garage runtime configuration and authored level/garage data.
- Garage capacity must be positive. Do not assume a fixed capacity of four in domain rules, transfer validation, completion, restart, or tests.
- The only player-triggered release operation is `ReleaseBatch(garageId)`.
- Batch release identifies the exit-nearest car and stages the complete consecutive same-color prefix. No individual car or destination is selected.
- Initial mixed source garages can contain multiple car colors.
- MixedSource garage admission is a Domain rule: an incoming car must match the current exit-nearest car. The player never selects a destination.
- A MixedSource garage can receive a car only when its color matches the current car nearest that garage's exit. Do not scan or compare against the other cars in the garage. Append an accepted car at the far end, opposite the exit, so the current next-to-exit car remains next.
- An empty garage accepts any color.
- The first incoming car to an Empty garage assigns its color.
- A Filling garage accepts only cars matching its assigned color. Batch release is its player-triggered removal and Domain traffic handles admission.
- A garage becomes Completed when occupancy equals configured capacity and every car has the same color. An assigned color is not required to meet this condition; when completion occurs, set the assigned color to that uniform car color.
- A full, uniform MixedSource garage becomes Completed.
- Completed garages remain occupied and permanently unavailable.
- Completed garages cannot release or receive cars.
- For all garages, append each accepted incoming car at the far end of the ordered queue, opposite the exit. Existing cars keep their order; the car nearest the exit remains the next car released.
- Filling and MixedSource garages become Empty when their last car leaves; clear any assigned color as part of the Domain transition.
- A positive, configurable per-garage release staging capacity is authored in level data. Current levels use four; this is not a Domain-wide constant.
- ReleaseBatch validates that the complete consecutive prefix fits before mutation. Road occupancy is not checked. Rejection leaves the garage and staging unchanged.
- Released cars are owned by Domain traffic staging and retain car identity/color, source garage ID, batch ID, batch order, and global release sequence. Each ID is owned by exactly one garage queue or staging record.
- Staging capacity remains occupied until a later traffic milestone implements admission/departure. No destination, route, movement, operation callback, or transfer reservation is part of this milestone.
- Restart rebuilds exact initial garage configuration/order and clears staged cars and release counters.
- Win when every car has been sorted into completed garages.
- The final loss condition is deferred while cars can circulate.
- Restart reconstructs the exact original state, including each garage's capacity, state, assigned color, car identities, and ordered car inventory.

## Initial Configuration Validation

- Empty starts with zero cars and no assigned color.
- MixedSource starts with at least one car and no assigned color.
- Filling starts with at least one car, an assigned color, and every car matching that color.
- Completed starts at configured capacity, with all cars the same color and the assigned color matching every car.
- Locked has no finalized initial-state behavior and must be reported as unsupported, not interpreted as another state.
- Every garage has positive capacity and starts with no more cars than its capacity.
- Car IDs are unique across the level and every car has a valid color.
- Invalid initial configuration returns a clear validation error. Do not silently change state, color, capacity, or car order to make it valid.
- A full uniform garage must be configured as Completed; a full uniform MixedSource or Filling initial state is invalid rather than silently promoted.

## Level Requirements

Create three configurable ScriptableObject level definitions in `Assets/GameContent/Levels` and validate them into fresh Domain boards through the Data assembly. Keep authored assets separate from mutable runtime state. Each asset must include initial garages/cars/capacities, direct road-node bindings, directed graph segments, fixed routes, and completion goals.

Level 1:
- Three colors.
- Single loop.
- Basic sorting.
- No obstacles.

Level 2:
- Four colors.
- Extended loop.
- More complex source arrangements.
- No obstacles.

Level 3:
- Five colors.
- Double loop.
- Traffic Gate obstacle.
- Gate opens when garage 101 is completed. Every authored route leaving source garage 5 crosses the gate so its cars cannot be transferred before that unlock condition.

All current level assets must pass initial-state, goal, graph, route, and gate structural validation. Verified traffic solutions are deferred until traffic admission and movement exist.

The authored levels contain 12, 16, and 20 cars respectively. Capacity four is an authored value for these assets only; runtime capacity remains configurable. Keep graph and fixed-route data structurally validated for later milestones; no manual transfer sequence or route execution is part of Revised Milestone 1.

Level-definition garage, car, road-node, road-segment, and Traffic Gate IDs must be positive. Enforce uniqueness for garage, car, node, segment, gate, and directed garage-pair route keys.

## Road System

Use a graph-based road model.

Support:
- Road nodes.
- Directed road segments.
- Direct garage connections to designated road graph nodes.
- Single-loop layouts.
- Double-loop layouts.
- Configurable blocked connections.
- Fixed authored routes containing source garage ID, destination garage ID, and ordered route node and segment IDs.

Validate route garage/node/segment references, directed node-to-node connectivity, and blocked connections or closed Traffic Gates as authored data. Route records are retained for later traffic milestones; Revised Milestone 1 does not select a route or animate cars along it.

Do not teleport cars between garages.

## Coding Standards

- Follow SOLID principles where appropriate.
- Use meaningful class, method and variable names.
- Prefer composition over unnecessary inheritance.
- Avoid unnecessary singletons and static mutable state.
- Use interfaces only when they provide meaningful extension points.
- Keep methods focused.
- Validate inputs.
- Handle edge cases.
- Avoid unnecessary allocations in frequently executed gameplay operations.
- Do not introduce unnecessary design patterns or frameworks.
- Do not use reflection-based gameplay systems without a clear requirement.

## Testing

Write EditMode tests for all important domain rules.

Test:
- Positive and configurable garage capacity, including completion at that configured capacity.
- Garage color assignment.
- MixedSource behavior: accept when incoming color matches the current next-to-exit car, append it at the far end, and still release the exit-nearest car; reject when its color appears elsewhere but does not match the next-to-exit car; verify rejection leaves all state and order unchanged.
- Filling behavior: accept a matching car at the far end, then verify the car nearest the exit is still released next.
- A full uniform MixedSource completes and receives the uniform color as its assigned color.
- Last-car removal from Filling changes it to Empty and clears assigned color.
- Invalid initial states (including unsupported Locked), capacities, duplicate car IDs, and invalid car colors are rejected with clear errors.
- Complete exit-side batch detection and first-different-color stopping.
- Atomic rejection when per-garage staging capacity is insufficient.
- Stable batch IDs, batch order, and release sequence.
- Unique ownership across garage queues and traffic staging; staged IDs cannot be received into another garage.
- Garage completion.
- Fixed-route reference and directed-connectivity validation.
- Blocked routes.
- Traffic Gate configuration and closed initial state.
- Restart state restoration.
- Loading every authored level and validating garage, car, graph, route, gate, goal, and initial-state data. Test batch release and exact restart independently from future traffic routing.
- Verifying Level 3's authored routes from Garage 5 all cross the configured gate; batch release does not open the gate.

Run tests after meaningful changes.

Never claim that tests pass unless they have actually been executed.

## Development Workflow

1. Inspect the existing project before modifying files.
2. Read PROJECT_SPEC.md and this AGENTS.md.
3. Implement only the requested milestone.
4. Explain the design before making major architectural changes.
5. Keep existing working code intact.
6. Avoid rewriting unrelated files.
7. Run available tests.
8. Report modified files and test results.
9. Identify unresolved issues.
10. Update documentation when architecture or implementation changes.

Do not generate the complete game in one operation.

Do not invent missing gameplay rules. Ask for clarification when a decision materially affects gameplay correctness.

## Visual Guidelines

- 2D top-down camera.
- Colorful cartoon cars.
- Clearly distinguishable car colors.
- Clean and readable garages.
- Smooth road curves.
- Clear garage selection and completion feedback.
- Responsive mobile layout.

Use original, project-owned artwork once gameplay is working. Keep Unity presentation assets replaceable through the visual theme and keep artwork generation tools Editor-only.

## Out of Scope

Do not implement:
- Main menu.
- Shops.
- Ads.
- Boosters.
- Currency.
- Multiplayer.
- Cloud saving.
- User accounts.
- Unnecessary progression systems.

## Definition of Done

A milestone is complete only when:
- Implementation is finished.
- Relevant tests pass.
- No unrelated regressions are introduced.
- The code follows the architecture.
- Documentation is updated where necessary.

Always prioritize a small, correct and polished game over unnecessary complexity.

## Revised Milestone 1: automatic batch release

This section supersedes earlier manual source-to-destination transfer and one-car transfer rules. The player selects a garage; a garage-level `ReleaseBatch(garageId)` identifies the exit-nearest car and stages the complete consecutive same-color prefix. The tapped parked car, if input is later added, does not choose the batch. There is no destination choice in this gameplay contract.

Each garage has a separately authored, positive `ReleaseStagingCapacity`; the existing level assets author four. The Domain validates the whole batch against remaining source staging capacity before mutating anything. Road occupancy is not checked at release time. Successful release removes the prefix from the garage and creates immutable traffic-owned records carrying car ID/color, source garage ID, batch ID, zero-based batch order, and monotonically increasing release sequence. The complete ID set must have exactly one owner across garage queues and traffic staging. Insufficient capacity or any invalid source rejects without state changes.

When the released prefix empties a garage, it becomes Empty and clears assigned color. If cars remain, its existing state/color remain valid. Completed garages cannot release. Restart recreates the exact initial garage snapshots, clears all staged cars and temporary release ordering, and begins fresh batch/release counters.

Application exposes `ReleaseBatch(garageId)` and returns the Domain result. It does not choose a destination or simulate movement. Garage-to-garage manual transfer is superseded by this rule and must not be offered as an alternate gameplay mechanic. Road graphs and authored route data remain available for later traffic milestones; this milestone does not move staged cars.
