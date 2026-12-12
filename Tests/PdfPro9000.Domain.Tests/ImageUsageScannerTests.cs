using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class ImageUsageScannerTests
    {
        [Fact]
        public void RecordsTheDrawnSizeOfAnImage()
        {
            var resources = new Resolver { ["Im0"] = Image(1) };
            var scanner = new ImageUsageScanner();

            scanner.Scan(new[] { Op("q"), Cm(200, 0, 0, 100, 50, 50), Do("Im0"), Op("Q") }, resources, AffineMatrix.Identity);

            Assert.Equal((200.0, 100.0), scanner.Largest[1]);
        }

        [Fact]
        public void KeepsTheLargestUseAndRestoresState()
        {
            var resources = new Resolver { ["Im0"] = Image(1) };
            var scanner = new ImageUsageScanner();
            var content = new[]
            {
                Op("q"), Cm(2, 0, 0, 2, 0, 0), Op("q"), Cm(50, 0, 0, 50, 0, 0), Do("Im0"), Op("Q"), Op("Q"),
                Cm(30, 0, 0, 30, 0, 0), Do("Im0"),
            };

            scanner.Scan(content, resources, AffineMatrix.Identity);

            Assert.Equal((100.0, 100.0), scanner.Largest[1]);
        }

        [Fact]
        public void FollowsFormsAndRotation()
        {
            var inner = new Resolver { ["Im9"] = Image(7) };
            var form = new XObjectInfo(3, true, new[] { Cm(0, 40, -20, 0, 0, 0), Do("Im9") }, new AffineMatrix(3, 0, 0, 3, 0, 0), inner);
            var scanner = new ImageUsageScanner();

            scanner.Scan(new[] { Do("Fm0") }, new Resolver { ["Fm0"] = form }, AffineMatrix.Identity);

            var (width, height) = scanner.Largest[7];
            Assert.Equal(120, width, 6);
            Assert.Equal(60, height, 6);
        }

        [Fact]
        public void IgnoresUnknownNamesAndUnbalancedRestore()
        {
            var scanner = new ImageUsageScanner();

            scanner.Scan(new[] { Op("Q"), Do("Missing"), Op("BT") }, new Resolver(), AffineMatrix.Identity);

            Assert.Empty(scanner.Largest);
        }

        [Fact]
        public void StopsAtSelfReferencingForms()
        {
            var resolver = new Resolver();
            resolver["Fm0"] = new XObjectInfo(5, true, new[] { Do("Fm0") }, AffineMatrix.Identity, resolver);
            var scanner = new ImageUsageScanner();

            scanner.Scan(new[] { Do("Fm0") }, resolver, AffineMatrix.Identity);

            Assert.Empty(scanner.Largest);
        }

        [Fact]
        public void Then_MatchesPdfConcatenation()
        {
            // Scale by 2, then move by (10, 0): a point at 1 lands at 12.
            var combined = new AffineMatrix(2, 0, 0, 2, 0, 0).Then(new AffineMatrix(1, 0, 0, 1, 10, 0));

            Assert.Equal(new PdfPoint(12, 2), combined.Apply(new PdfPoint(1, 1)));
        }

        private static XObjectInfo Image(int id) => new(id, false, Array.Empty<ContentOperator>(), AffineMatrix.Identity, null);

        private static ContentOperator Op(string name) => new(name, Array.Empty<double>());

        private static ContentOperator Cm(double a, double b, double c, double d, double e, double f) => new("cm", new[] { a, b, c, d, e, f });

        private static ContentOperator Do(string name) => new("Do", Array.Empty<double>(), name);

        private sealed class Resolver : Dictionary<string, XObjectInfo>, IXObjectResolver
        {
            public XObjectInfo? Resolve(string name) => TryGetValue(name, out var value) ? value : null;
        }
    }
}
