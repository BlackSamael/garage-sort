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
- Each transfer moves exactly one car.
- Source selection always removes the car nearest the garage exit.
- Initial mixed source garages can contain multiple car colors.
- A MixedSource garage can act as both a source and destination while available; a release removes exactly its next-to-exit car.
- A MixedSource garage can receive a car only when its color matches the current car nearest that garage's exit. Do not scan or compare against the other cars in the garage. Append an accepted car at the far end, opposite the exit, so the current next-to-exit car remains next.
- An empty garage accepts any color.
- The first incoming car to an Empty garage assigns its color.
- A Filling garage accepts only cars matching its assigned color and can be both a source and a destination.
- A garage becomes Completed when occupancy equals configured capacity and every car has the same color. An assigned color is not required to meet this condition; when completion occurs, set the assigned color to that uniform car color.
- A full, uniform MixedSource garage becomes Completed.
- Completed garages remain occupied and permanently unavailable.
- Completed garages cannot release or receive cars.
- For all garages, append each accepted incoming car at the far end of the ordered queue, opposite the exit. Existing cars keep their order; the car nearest the exit remains the next car released.
- Filling and MixedSource garages become Empty when their last car leaves; clear any assigned color as part of the Domain transition.
- Cars travel between garages using connected looping road paths.
- Only one transfer can be active at a time.
- The Domain owns authoritative transfer state and car ownership. During a transfer, the car is owned by the Domain's explicit in-transit state, not by either garage or Presentation.
- BeginTransfer validates the source, destination, fixed authored route, directed graph continuity, and current blocked-connection/Traffic Gate conditions before changing state. A failed begin has no side effects.
- A successful BeginTransfer removes exactly one exit-nearest car from its source, records its exact source queue index and pre-transfer source state/color, and reserves one destination capacity slot.
- CompleteTransfer appends the in-transit car at the far end of the reserved destination. CancelTransfer restores the car at its exact original source queue position and restores the source state/assigned color, then releases the destination reservation.
- Domain-generated operation IDs identify the active transfer and are not reused across restart. Duplicate or stale completion/cancellation callbacks are rejected without mutation. Restart rebuilds the exact original board and clears active transfer state, making callbacks from the previous state stale.
- At all times, each car ID has exactly one owner: one garage queue or the active in-transit state. Transfers must never duplicate or lose cars.
- Invalid transfers must not mutate gameplay state.
- Win when every car has been sorted into completed garages.
- Lose when unsorted cars remain and no legal transfer is possible.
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

Create three configurable ScriptableObject level definitions in `Assets/GameContent/Levels` and validate them into fresh Domain boards through the Data assembly. Keep authored assets separate from mutable runtime state. Each asset must include initial garages/cars/capacities, direct road-node bindings, directed graph segments, fixed routes, completion goals, and a reproducible winning sequence.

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

All levels must have verified winning solutions.

The authored levels contain 12, 16, and 20 cars respectively. Capacity four is an authored value for these assets only; runtime capacity remains configurable. Author one route for each ordered pair of distinct garages, validate route connectivity and references, and replay every recorded winning transfer through `TransferCoordinator` using its returned operation ID.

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

Validate route garage/node/segment references, directed node-to-node connectivity, and blocked connections or closed Traffic Gates. Route selection uses the authored route for the source/destination pair; do not use route discovery or shortest-path routing. The Domain validates and returns the fixed route. Unity presentation animates the car along that returned route.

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
- Single-car transfer.
- Invalid transfers.
- Transfer begin, completion, cancellation, destination reservation, and exact source-position restoration.
- Stale and duplicate completion/cancellation callbacks.
- One active transfer and no car duplication or loss across in-transit ownership.
- Garage completion.
- Fixed-route reference and directed-connectivity validation.
- Blocked routes.
- Traffic Gate unlocking.
- Win and lose conditions.
- Restart state restoration.
- Loading and validating every authored level asset, including unique IDs, direct garage bindings, complete fixed-route tables, goals, and initial garage invariants.
- Replaying each level's complete winning sequence through the Domain and Application APIs; verify exit-nearest selection, all target garages Completed, no active transfer or reservation, the win predicate, and exact restart reconstruction.
- Verifying Level 3's configured gate blocks its route before the unlock garage completes and permits it afterward.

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
