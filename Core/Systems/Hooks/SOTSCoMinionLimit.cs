
using System;
using System.Reflection;
using InfernalEclipseAPI.Core.Configs;
using InfernalEclipseAPI.Core.Systems.Compatibility;
using MonoMod.RuntimeDetour;
using SOTS;
using Terraria;
using Terraria.ModLoader;

namespace InfernalEclipseAPI.Core.Systems.Hooks
{
    [JITWhenModsEnabled(InfernalCrossmod.SOTS.Name)]
    [ExtendsFromMod(InfernalCrossmod.SOTS.Name)]
    public sealed class SOTSCoMinionLimit : ModSystem
    {
        private Hook coMinionUnitHook;

        private static int bloomingHookType;
        private static int woeBallType;
        private static int bundleSnakeType;

        private delegate void OrigCoMinionUnit(SOTSProjectile self, Projectile projectile);

        private delegate void HookCoMinionUnit(OrigCoMinionUnit orig, SOTSProjectile self, Projectile projectile);

        public override bool IsLoadingEnabled(Mod mod)
        {
            return InfernalConfig.Instance.SOTSBalanceChanges;
        }

        public override void PostSetupContent()
        {
            if (!ModLoader.TryGetMod("SOTS", out Mod sots))
                return;

            if (!sots.TryFind<ModProjectile>("BloomingHookMinion", out var bloomingHook) || !sots.TryFind<ModProjectile>("WoeBall", out var woeBall) || !sots.TryFind<ModProjectile>("BundleSnakeMinion", out var bundleSnake))
            {
                return;
            }

            bloomingHookType = bloomingHook.Type;
            woeBallType = woeBall.Type;
            bundleSnakeType = bundleSnake.Type;

            MethodInfo method = typeof(SOTSProjectile).GetMethod("CoMinionUnit",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                new[] { typeof(Projectile) },
                null
            );

            if (method == null)
            {
                return;
            }

            coMinionUnitHook = new Hook(method, Hook_CoMinionUnit);
        }

        private static void Hook_CoMinionUnit(
            OrigCoMinionUnit orig,
            SOTSProjectile self,
            Projectile projectile)
        {
            if (projectile.owner < 0 || projectile.owner >= Main.maxPlayers)
                return;

            Player player = Main.player[projectile.owner];

            if (!SOTSProjectile.IsValidForCoMinions(player, projectile))
                return;

            SOTSPlayer modPlayer = SOTSPlayer.ModPlayer(player);

            int maximum = Math.Max(
                0,
                (int)Math.Floor((double)player.maxMinions)
            );

            // Each type is checked independently
            HandleCoMinion(
                self,
                projectile,
                modPlayer.symbioteDamage,
                bloomingHookType,
                ref self.bloomingHookAssignment,
                maximum
            );

            HandleCoMinion(
                self,
                projectile,
                modPlayer.BundleSnakeDamage,
                bundleSnakeType,
                ref self.SnakeAssignment,
                maximum
            );

            HandleCoMinion(
                self,
                projectile,
                modPlayer.LittleWoeDamage,
                woeBallType,
                ref self.WoeAssignment,
                maximum
            );
        }

        private static void HandleCoMinion(
            SOTSProjectile self,
            Projectile source,
            int damage,
            int type,
            ref int assignment,
            int maximum)
        {
            if (damage <= 0)
            {
                assignment = -1;
                return;
            }

            if (assignment >= 0)
            {
                if (assignment < Main.maxProjectiles)
                {
                    Projectile current = Main.projectile[assignment];

                    bool valid =
                        current.active &&
                        current.type == type &&
                        (int)(current.ai[0] + 0.5f) == source.identity;

                    if (valid)
                    {
                        current.timeLeft = 6;
                        return;
                    }
                }

                assignment = -1;
            }

            int count = CountMinions(source.owner, type);

            if (count >= maximum)
                return;

            SOTSProjectile.CoMinion(source, damage, type, ref assignment);
        }

        private static int CountMinions(int owner, int type)
        {
            int count = 0;

            foreach (Projectile projectile in Main.projectile)
            {
                if (projectile.active &&
                    projectile.owner == owner &&
                    projectile.type == type)
                {
                    count++;
                }
            }

            return count;
        }

        public override void PostUpdatePlayers()
        {
            if (Main.myPlayer < 0 || Main.myPlayer >= Main.maxPlayers)
                return;

            Player player = Main.player[Main.myPlayer];

            if (!player.active)
                return;

            int maximum = Math.Max(
                0,
                (int)Math.Floor((double)player.maxMinions)
            );

            TrimMinions(player.whoAmI, bloomingHookType, maximum);
            TrimMinions(player.whoAmI, bundleSnakeType, maximum);
            TrimMinions(player.whoAmI, woeBallType, maximum);
        }

        private static void TrimMinions(int owner, int type, int maximum)
        {
            if (type <= 0)
                return;

            int count = CountMinions(owner, type);

            for (int i = Main.maxProjectiles - 1;
                 i >= 0 && count > maximum;
                 i--)
            {
                Projectile projectile = Main.projectile[i];

                if (projectile.active &&
                    projectile.owner == owner &&
                    projectile.type == type)
                {
                    projectile.Kill();
                    count--;
                }
            }
        }

        public override void Unload()
        {
            coMinionUnitHook?.Dispose();
            coMinionUnitHook = null;

            bloomingHookType = 0;
            woeBallType = 0;
            bundleSnakeType = 0;
        }
    }
}
