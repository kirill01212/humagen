using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace PapaNov.Humagen
{
    public partial struct CharacterPreset
    {
        /// <summary>Start a refit. Advance and dispose the request on Unity's main thread.</summary>
        public CharacterFit BeginFit(float armLift = 0, Transform parent = null)
        {
            if (!float.IsFinite(armLift)) throw new ArgumentOutOfRangeException(nameof(armLift));
            return new CharacterFit(Validated(), Mathf.Clamp01(armLift), parent);
        }
    }

    /// <summary>
    /// Creates an unpublished figure in stages. Call Step once per frame until true,
    /// then Take to acquire the figure. Dispose also cancels an unfinished request.
    /// </summary>
    public sealed class CharacterFit : IDisposable
    {
        readonly CharacterPreset preset;
        readonly Transform parent;
        readonly float lift;
        readonly bool hasParent;
        Figure result;
        IEnumerator<Task> stages;
        Task pending;
        bool ready, disposed;

        /// <summary>Current computation or most recently submitted main-thread stage.</summary>
        public string Stage { get; internal set; } = "Start";

        /// <summary>True while the current worker is busy. A queue can wait for
        /// it to finish before dropping a superseded request to bound CPU usage.</summary>
        public bool IsComputing => pending != null && !pending.IsCompleted;

        internal CharacterFit(CharacterPreset preset, float lift, Transform parent)
        {
            this.preset = preset;
            this.lift = lift;
            this.parent = parent;
            hasParent = !ReferenceEquals(parent,null);
        }

        // Worker step. WebGL players have no threads, so the same step runs
        // inline there and the stage reports a completed or faulted task.
        internal static Task Offload(Action work)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { work(); return Task.CompletedTask; }
            catch (Exception error) { return Task.FromException(error); }
#else
            return Task.Run(work);
#endif
        }

        public bool Step()
        {
            if (disposed) throw new ObjectDisposedException(nameof(CharacterFit));
            try
            {
                if (hasParent && !parent) throw new InvalidOperationException("The parent was destroyed during fitting.");
                if (ready) return true;
                if (stages == null)
                {
                    result = new Figure(parent,preset.build,preset.outfit,preset.detail,lift,true);
                    stages = result.FitStages(this,preset,lift).GetEnumerator();
                    return false;
                }
                if (pending != null)
                {
                    if (!pending.IsCompleted) return false;
                    pending.GetAwaiter().GetResult();
                    pending = null;
                }
                if (!stages.MoveNext())
                {
                    Stage = "Ready";
                    ready = true;
                }
                else pending = stages.Current;
                return ready;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>Transfer ownership to the caller, who must eventually dispose the figure.</summary>
        public Figure Take()
        {
            if (!ready || disposed) throw new InvalidOperationException("No completed fit to take.");
            if (!result.Root) throw new InvalidOperationException("The pending figure was destroyed.");
            result.Root.gameObject.SetActive(true);
            var figure = result;
            result = null;
            Dispose();
            return figure;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            // A submitted calculation finishes on its private arrays. No worker
            // publishes any Unity object or reads the shared wardrobe caches.
            pending?.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            stages?.Dispose();
            result?.Dispose();
            pending = null;
            stages = null;
            result = null;
        }
    }

    internal sealed partial class BodySurface
    {
        // Trigger both resource readers and the shared topology on the main thread.
        internal static void PrepareSources()
        {
            _ = Anatomy.data.count;
            _ = BodyHuman.Data.quads.Length;
            _ = BreastMorphs.data.targets.Length;
            loopSources ??= new HashSet<int>(Border[2]);
        }
    }

    public sealed partial class Figure
    {
        internal IEnumerable<Task> FitStages(CharacterFit request, CharacterPreset preset, float lift)
        {
            request.Stage = "Body surface";
            BodySurface.PrepareSources();
            var field = Field;
            yield return CharacterFit.Offload(() => { _ = field.Surface; });
            clothing.SetVector("_NeckProfile",field.Surface.NeckProfile);

            // Private until Wear. A synchronous Dress elsewhere remains free to use its caches.
            var outfit = new Wardrobe.Outfit(Wardrobe.WithBase(preset.outfit),Detail == DetailProfile.Scene);
            var kit = new Wardrobe.Kit {outfit=outfit,users=1};
            try
            {
                foreach (var task in Tailor.DraftStages(request,field,kit)) yield return task;
                request.Stage = "Attach clothing";
                Wear(kit);
            }
            finally
            {
                if (Kit != kit) Wardrobe.Release(kit);
            }
            yield return null;
            request.Stage = "Join head";
            JoinHead(preset.build);
            yield return null;
            request.Stage = "Pose";
            PreparePose(lift);
            yield return null;

            Vector3[] lower = null;
            for (int g=0; g<drape.Length; ++g)
            {
                var cut = drape[g];
                if (cut == null || !layers[g].enabled) continue;
                request.Stage = g == 0 ? "Relax clothing" : "Settle vest";
                var input = cut.Capture(layers[g],joint);
                var support = lower;
                yield return CharacterFit.Offload(() => cut.Solve(input,support));
                request.Stage = "Apply clothing";
                lower = cut.Apply(input,layers[g],joint);
                yield return null;
            }
            FinishPose();
        }

        internal sealed partial class Tailor
        {
            internal static IEnumerable<Task> DraftStages(CharacterFit request, BodyField field, Wardrobe.Kit kit)
            {
                var groups = new Tailor[kit.meshes.Length];
                bool budget = UseAssetHead;
                for (int g=0; g<groups.Length; ++g)
                {
                    request.Stage = "Draft base";
                    var tailor = groups[g] = BeginDraft(field,kit,g,kit.pieces);
                    yield return null;
                    foreach (var item in kit.outfit.items)
                    {
                        if ((item.slot==Slot.Vest) != (g==Wardrobe.VestGroup)) continue;
                        budget &= item.pattern;
                        request.Stage = item.id;
                        // Field and the two stretch suits use a private surface and lists.
                        // Other factories can load resources or consult shared caches.
                        if (item.id=="wood-coat" || item.id=="wood-pants" ||
                            item.id=="thermal-base" || item.id=="dive-full")
                            yield return CharacterFit.Offload(() => tailor.AddPiece(item));
                        else
                        {
                            tailor.AddPiece(item);
                            yield return null;
                        }
                    }
                }
                if (budget)
                {
                    request.Stage = "Fit budget";
                    FitBudget(groups,kit);
                    yield return null;
                }
                for (int g=0; g<groups.Length; ++g)
                {
                    request.Stage = "Upload";
                    kit.Publish(g,groups[g].Upload(g));
                    yield return null;
                }
            }
        }
    }
}
