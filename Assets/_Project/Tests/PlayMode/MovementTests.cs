using System.Collections;
using NUnit.Framework;
using Spy.Player;
using UnityEngine;
using UnityEngine.TestTools;

namespace Spy.Tests
{
    /// <summary>Spies walk at pedestrian pace and can run, much faster.</summary>
    public class MovementTests : HostTestBase
    {
        // Pedestrians (NpcAgent) walk 2.4–3.4 tiles/s.
        const float PedestrianMin = 2.4f, PedestrianMax = 3.4f;

        [UnityTest]
        public IEnumerator WalkingMatchesPedestriansAndRunningIsFaster()
        {
            yield return StartHostInGame();
            var controller = HostPlayer.GetComponent<PlayerController>();
            controller.enabled = true;

            Assert.That(controller.WalkSpeed, Is.InRange(PedestrianMin, PedestrianMax), "Walking should blend in with pedestrians");
            Assert.That(controller.RunSpeed, Is.GreaterThan(PedestrianMax * 1.4f), "Running should clearly stand out");

            float walked = 0, ran = 0;
            yield return Measure(controller, run: false, d => walked = d);
            yield return Measure(controller, run: true, d => ran = d);

            Assert.That(walked, Is.EqualTo(controller.WalkSpeed).Within(0.35f), "Walking distance in one second");
            Assert.That(ran, Is.EqualTo(controller.RunSpeed).Within(0.5f), "Running distance in one second");
            Assert.That(controller.IsRunning, Is.False, "Not running once stopped");
        }

        /// <summary>Moves right for one second along the open road between the south and middle rows of blocks.</summary>
        IEnumerator Measure(PlayerController controller, bool run, System.Action<float> result)
        {
            yield return MoveHostTo(new Vector2(-40f, -13f));
            Vector2 start = HostPlayer.transform.position;
            controller.Drive(Vector2.right, run);
            Assert.That(controller.IsRunning, Is.EqualTo(run));
            yield return new WaitForSeconds(1f);
            controller.Drive(Vector2.zero, false);
            yield return new WaitForFixedUpdate();
            result(Vector2.Distance(start, HostPlayer.transform.position));
            controller.StopDriving();
        }
    }
}
