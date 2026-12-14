using System.Collections.Generic;
using UnityEngine;

namespace Zastava
{
    internal sealed partial class Battle
    {
        public const float EnemyRadius = 0.19f;
        private const float AttackReach = 1.03f;
        private static readonly float[] SteeringAngles = { 0, 24, -24, 45, -45, 70, -70, 90, -90 };
        private static readonly Vector2Int[] Directions = {
            Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down,
        };

        private readonly struct Approach
        {
            public readonly Structure Target;
            public readonly Vector2Int Next;
            public readonly int Steps;

            public Approach(Structure target, Vector2Int next, int steps)
            {
                Target = target;
                Next = next;
                Steps = steps;
            }
        }

        private Approach[,] routes;
        private bool[,] blockedCells;

        public IEnumerable<Vector2Int> PreviewRoute(Vector2Int start)
        {
            for (Vector2Int cell = start; ContainsCell(cell);)
            {
                var route = RouteAt(cell);
                if (route.Target == null)
                    yield break;
                yield return cell;
                if (route.Steps == 0)
                    yield break;
                cell = route.Next;
            }
        }

        private Approach RouteAt(Vector2Int cell)
        {
            if (routes == null)
                routes = CalculateRoutes();
            return routes[cell.x, cell.y];
        }

        private Approach[,] CalculateRoutes()
        {
            var result = new Approach[Width, Height];
            var blocked = new bool[Width, Height];
            foreach (var rock in Level.Rocks)
                blocked[rock.x, rock.y] = true;
            foreach (var deposit in Deposits)
                blocked[deposit.Cell.x, deposit.Cell.y] = true;
            foreach (var building in Structures)
                blocked[building.Cell.x, building.Cell.y] = true;
            blockedCells = blocked;

            var search = new Queue<Vector2Int>();
            foreach (var building in Structures)
                foreach (var direction in Directions)
                {
                    var cell = building.Cell + direction;
                    if (!ContainsCell(cell) || blocked[cell.x, cell.y] || result[cell.x, cell.y].Target != null)
                        continue;
                    result[cell.x, cell.y] = new Approach(building, cell, 0);
                    search.Enqueue(cell);
                }

            // A shared breadth-first search gives each free tile its shortest route to any attackable structure.
            while (search.Count > 0)
            {
                var cell = search.Dequeue();
                var route = result[cell.x, cell.y];
                foreach (var direction in Directions)
                {
                    var neighbor = cell + direction;
                    if (!ContainsCell(neighbor) || blocked[neighbor.x, neighbor.y] || result[neighbor.x, neighbor.y].Target != null)
                        continue;
                    result[neighbor.x, neighbor.y] = new Approach(route.Target, cell, route.Steps + 1);
                    search.Enqueue(neighbor);
                }
            }
            return result;
        }

        private float DistanceToBuilding(Enemy enemy)
        {
            var route = RouteAt(enemy.Cell);
            return route.Target == null ? float.PositiveInfinity
                : Mathf.Max(0, route.Steps - 1) + Vector2.Distance(enemy.Position, route.Next);
        }

        private void WalkToBuilding(Enemy enemy, float movement)
        {
            var cell = enemy.Cell;
            var route = RouteAt(cell);
            if (route.Target == null)
                return;
            if (route.Steps == 0 && Vector2.Distance(enemy.Position, route.Target.Cell) <= AttackReach)
            {
                AttackBuilding(enemy, route.Target);
                return;
            }
            if (!MoveAroundCrowd(enemy, route.Next, movement))
            {
                // Try another approach tile when the current lane is occupied.
                Vector2Int alternate = cell;
                int best = int.MaxValue;
                foreach (var direction in Directions)
                {
                    var option = cell + direction;
                    if (!ContainsCell(option) || option == route.Next || blockedCells[option.x, option.y])
                        continue;
                    var other = RouteAt(option);
                    if (other.Target != null && other.Steps < best && other.Steps <= route.Steps + 1
                        && CanStand(option, enemy))
                    {
                        alternate = option;
                        best = other.Steps;
                    }
                }
                if (alternate != cell)
                    MoveAroundCrowd(enemy, alternate, movement);
            }
            if (enemy.Cell != cell)
                enemy.PreviousCells.Add(cell);
        }

        private void Retreat(Enemy enemy, float movement)
        {
            int previous = enemy.PreviousCells.Count - 1;
            Vector2Int goal = previous >= 0 ? enemy.PreviousCells[previous] : Entrances[enemy.EntryIndex];
            MoveAroundCrowd(enemy, goal, movement);
            if (previous >= 0 && enemy.Cell == goal)
                enemy.PreviousCells.RemoveAt(previous);
        }

        private bool MoveAroundCrowd(Enemy enemy, Vector2 target, float movement)
        {
            Vector2 desired = Vector2.ClampMagnitude(target - enemy.Position, movement);
            if (desired.sqrMagnitude < 0.000001f)
                return false;
            foreach (float angle in SteeringAngles)
            {
                float radians = angle * enemy.SteeringSide * Mathf.Deg2Rad;
                float cosine = Mathf.Cos(radians), sine = Mathf.Sin(radians);
                Vector2 step = new Vector2(cosine * desired.x - sine * desired.y, sine * desired.x + cosine * desired.y);
                Vector2 candidate = enemy.Position + step;
                if (CanStand(candidate, enemy))
                {
                    enemy.Position = candidate;
                    return true;
                }
            }
            return false;
        }

        private bool CanStand(Vector2 point, Enemy except = null)
        {
            if (routes == null)
                routes = CalculateRoutes();
            Vector2 radius = Vector2.one * EnemyRadius;
            var low = Vector2Int.FloorToInt(point + Vector2.one * 0.5f - radius);
            var high = Vector2Int.FloorToInt(point + Vector2.one * 0.5f + radius);
            if (!ContainsCell(low) || !ContainsCell(high))
                return false;
            for (int x = low.x; x <= high.x; x++)
                for (int y = low.y; y <= high.y; y++)
                {
                    if (!blockedCells[x, y])
                        continue;
                    Vector2 nearest = new Vector2(Mathf.Clamp(point.x, x - 0.5f, x + 0.5f),
                        Mathf.Clamp(point.y, y - 0.5f, y + 0.5f));
                    if ((point - nearest).sqrMagnitude < EnemyRadius * EnemyRadius)
                        return false;
                }
            foreach (var enemy in Enemies)
                if (enemy != except && enemy.Hp > 0 && (point - enemy.Position).sqrMagnitude < 4 * EnemyRadius * EnemyRadius)
                    return false;
            return true;
        }
    }
}
