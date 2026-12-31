using BDSMGame.Core;
using NUnit.Framework;
using UnityEngine;

namespace BDSMGame.Tests.EditMode
{
    public class SmokeTest
    {
        [Test]
        public void CoreAssemblyAndEditorEnvironmentAreValid()
        {
            Assert.That(typeof(AssemblyMarker).Assembly.GetName().Name, Is.EqualTo("BDSMGame.Core"));
            Assert.That(Application.isEditor, Is.True);
        }
    }
}
