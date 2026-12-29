using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>
    /// The pictures of the menus as they are imported for the phone (U3.3.20, OI-33). iOS leaves a picture with smaller copies uncompressed
    /// when a side is no power of two: such a picture needs "Non-Power of 2: To Larger", or no smaller copies.
    /// </summary>
    public sealed class MenuPictureTests
    {
        [Test]
        public void LargePicturesAreCompressed()
        {
            var large = Resources.LoadAll<Texture2D>("UI").Where(picture => Mathf.Max(picture.width,picture.height) > 512).ToArray();
            Assert.GreaterOrEqual(large.Length,17,"the menus have their pictures");
            foreach (var picture in large)
                Assert.IsTrue(GraphicsFormatUtility.IsCompressedFormat(picture.graphicsFormat),picture.name + " is " + picture.width + "x" + picture.height + ", " + picture.format);
        }

        /// <summary>A car fills a phone in the garage and is a thumbnail in race setup.</summary>
        [Test]
        public void CarsHaveSmallerCopies()
        {
            var cars = Resources.LoadAll<Texture2D>("UI").Where(picture => picture.name.StartsWith("car-")).ToArray();
            Assert.AreEqual(6,cars.Length);
            foreach (var car in cars) Assert.Greater(car.mipmapCount,1,car.name);
        }
    }
}
