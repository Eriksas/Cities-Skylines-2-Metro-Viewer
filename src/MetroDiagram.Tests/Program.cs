using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Xml.Linq;
using MetroDiagram.Core.Exporting;
using MetroDiagram.Core.Geometry;
using MetroDiagram.Core.Loading;
using MetroDiagram.Core.Models;
using MetroDiagram.Core.Validation;
using MetroDiagram.Engine;
using MetroDiagram.Rendering;

return TestSuite.RunAll();

// Wraps the former top-level test program so both entry points share one test
// catalog: RunAll() keeps the classic `dotnet run` runner used by scripts and
// CI, and XunitAdapter exposes the same catalog to `dotnet test`. Members keep
// their original zero indentation to preserve history.
internal static class TestSuite
{
private static readonly SampleExpectation[] samples =
[
    new("sample-metro-small.json", "Example Metroville", ["Central", "North Pier"], 1, false),
    new("sample-metro-interchange.json", "Interchange City", ["Crossroads", "Blue Line", "Green Line"], 2, true),
    new("sample-metro-branch.json", "Branchwater", ["Junction", "Orange Main", "Orange Branch"], 2, true),
    new("sample-metro-loop.json", "Loop City", ["Harbor", "Circle Line", "Convention Spur"], 2, true),
    new("sample-metro-missing-fields.json", "Unnamed City", ["Station 1", "Station 3", "Needs Color", "Line 2"], 2, true),
    new("sample-metro-large-network.json", "Greater Sample City", ["Central", "Airport", "Purple Line"], 5, true),
    new("sample-metro-pathpoints.json", "Path Geometry City", ["West", "Central Bend", "Path Line"], 1, false)
];

public static readonly List<(string Name, Action Test)> tests =
[
    ("all sample JSON files load and render valid SVG", () => AllSamplesLoadAndRender(samples)),
    ("legend sorts numeric line names naturally", LegendSortsNumericLineNamesNaturally),
    ("renderer builds stable diagram title fallbacks", RendererBuildsStableDiagramTitleFallbacks),
    ("transit-map style adds official map framing", TransitMapStyleAddsOfficialMapFraming),
    ("transit-map header includes city name when available", TransitMapHeaderIncludesCityNameWhenAvailable),
    ("transit-map style keeps standard style unchanged", TransitMapStyleKeepsStandardStyleUnchanged),
    ("schematic product layout honors explicit standard style", SchematicProductLayoutHonorsExplicitStandardStyle),
    ("schematic product layout honors disabled service family merge", SchematicProductLayoutHonorsDisabledServiceFamilyMerge),
    ("transit-map legend explains express marker", TransitMapLegendExplainsExpressMarker),
    ("transit-map legend explains station hierarchy", TransitMapLegendExplainsStationHierarchy),
    ("transit-map route badges avoid placed labels", TransitMapRouteBadgesAvoidPlacedLabels),
    ("transit-map route badges avoid each other", TransitMapRouteBadgesAvoidEachOther),
    ("renderer sanitizes XML text values", RendererSanitizesXmlTextValues),
    ("schematic-v2 preserves stop order and adjacency", SchematicV2PreservesStopOrderAndAdjacency),
    ("schematic-v2 preserves interchange node", SchematicV2PreservesInterchangeNode),
    ("schematic-v2 spacing does not reverse close stations", SchematicV2SpacingDoesNotReverseCloseStations),
    ("schematic-v2 reports remaining dense station pairs", SchematicV2ReportsRemainingDenseStationPairs),
    ("schematic-v2 relaxes sharp detour station", SchematicV2RelaxesSharpDetourStation),
    ("schematic-v2 uses topology-rich family variant for shared corridors", SchematicV2UsesTopologyRichFamilyVariantForSharedCorridors),
    ("schematic-v2 preserves shared corridor edge", SchematicV2PreservesSharedCorridorEdge),
    ("schematic-v2 shared edge guides do not inject neighboring branch stations", SchematicV2SharedEdgeGuidesDoNotInjectNeighboringBranchStations),
    ("schematic-v2 renders exact shared platform corridors", SchematicV2RendersExactSharedPlatformCorridors),
    ("schematic-v2 renders exact shared edge with express family", SchematicV2RendersExactSharedEdgeWithExpressFamily),
    ("schematic-v2 renders three-family exact shared edge visibly", SchematicV2RendersThreeFamilyExactSharedEdgeVisibly),
    ("schematic-v2 collapses same-number branch platform lanes", SchematicV2CollapsesSameNumberBranchPlatformLanes),
    ("schematic-v2 orders shared platform lanes by continuation side", SchematicV2OrdersSharedPlatformLanesByContinuationSide),
    ("schematic-v2 chooses canonical service route by stop count", SchematicV2ChoosesCanonicalServiceRouteByStopCount),
    ("schematic-v2 hides express variant geometry", SchematicV2HidesExpressVariantGeometry),
    ("schematic-v2 marks express service family with center stripe", SchematicV2MarksExpressServiceFamilyWithCenterStripe),
    ("schematic-map applies product map defaults", SchematicMapAppliesProductMapDefaults),
    ("schematic-map uses compact frame for small simple networks", SchematicMapUsesCompactFrameForSmallSimpleNetworks),
    ("schematic-map linearizes simple ordinary route runs", SchematicMapLinearizesSimpleOrdinaryRouteRuns),
    ("schematic-map straightens anchor-bounded ordinary corridors", SchematicMapStraightensAnchorBoundedOrdinaryCorridors),
    ("schematic-map preserves genuinely long station gaps", SchematicMapPreservesGenuinelyLongStationGaps),
    ("schematic-map normalizes near-octilinear route segments", SchematicMapNormalizesNearOctilinearRouteSegments),
    ("schematic-map straightens shallow ordinary kinks", SchematicMapStraightensShallowOrdinaryKinks),
    ("schematic-map treats same visible-lane branch stations as movable corridor nodes", SchematicMapTreatsSameVisibleLaneBranchStationsAsMovableCorridorNodes),
    ("schematic-map preserves octilinear grammar across output sizes", SchematicMapPreservesOctilinearGrammarAcrossOutputSizes),
    ("schematic-map collapses mirrored out-and-back service chains", SchematicMapCollapsesMirroredOutAndBackServiceChains),
    ("schematic-map separates non-adjacent route station overlaps", SchematicMapSeparatesNonAdjacentRouteStationOverlaps),
    ("schematic-map synthetic bends protect long non-octilinear segments by default", SchematicMapSyntheticBendsProtectLongNonOctilinearSegmentsByDefault),
    ("schematic-map inserts synthetic bends for locked non-octilinear segments", SchematicMapInsertsSyntheticBendsForLockedNonOctilinearSegments),
    ("schematic-map inserts compact bends for short non-octilinear segments", SchematicMapInsertsCompactBendsForShortNonOctilinearSegments),
    ("schematic-map synthetic bends leave geographic unchanged", SchematicMapSyntheticBendsLeaveGeographicUnchanged),
    ("schematic-map adds local clearance near unrelated route segments", SchematicMapAddsLocalClearanceNearUnrelatedRouteSegments),
    ("schematic-map renders non-station route crossings as direct pass-through", SchematicMapRendersNonStationRouteCrossingsAsDirectPassThrough),
    ("schematic-map does not bridge station crossings", SchematicMapDoesNotBridgeStationCrossings),
    ("coincident station separation does not depend on the process", CoincidentStationSeparationDoesNotDependOnTheProcess),
    ("schematic-anneal renders deterministic valid svg", SchematicAnnealRendersDeterministicValidSvg),
    ("schematic-anneal enforces minimum station spacing", SchematicAnnealEnforcesMinimumStationSpacing),
    ("schematic-anneal audit reports non-increasing quality cost", SchematicAnnealAuditReportsNonIncreasingQualityCost),
    ("schematic-anneal races starts and charges per direction change", SchematicAnnealRacesStartsAndChargesPerDirectionChange),
    ("route corners round without detaching station markers", RouteCornersRoundWithoutDetachingStationMarkers),
    ("octilinear snap puts runs exactly on a heading", OctilinearSnapPutsRunsExactlyOnAHeading),
    ("schematic-anneal is untouched by the beta passes", SchematicAnnealIsUntouchedByTheBetaPasses),
    ("density relief only treats networks that are uneven", DensityReliefOnlyTreatsNetworksThatAreUneven),
    ("plain stops are lifted out of bends, interchanges are not", PlainStopsAreLiftedOutOfBendsInterchangesAreNot),
    ("snapped layout stays clear of the header banner", SnappedLayoutStaysClearOfTheHeaderBanner),
    ("corridor lanes stop lines drawing over each other", CorridorLanesStopLinesDrawingOverEachOther),
    ("renaming a station changes its label and nothing else", RenamingAStationChangesItsLabelAndNothingElse),
    ("station names survive the game handing out new ids", StationNamesSurviveTheGameHandingOutNewIds),
    ("station name list follows the lines and finds unnamed stops", StationNameListFollowsTheLinesAndFindsUnnamedStops),
    ("in-game corridor lanes ship with the snap that needs them", InGameCorridorLanesShipWithTheSnapThatNeedsThem),
    ("octilinear snap never puts two stations on one spot", OctilinearSnapNeverPutsTwoStationsOnOneSpot),
    ("corridor lanes separate lines only where they run together", CorridorLanesSeparateLinesOnlyWhereTheyRunTogether),
    ("corridor lanes order lines by where they turn off", CorridorLanesOrderLinesByWhereTheyTurnOff),
    ("a line that turns back leaves no stub past the station", ALineThatTurnsBackLeavesNoStubPastTheStation),
    ("plain stops slide off corners and interchanges do not", PlainStopsSlideOffCornersAndInterchangesDoNot),
    ("a loop line closes at the station it starts from", ALoopLineClosesAtTheStationItStartsFrom),
    ("both renderers keep every line on every station it serves", BothRenderersKeepEveryLineOnEveryStationItServes),
    ("a line's names stay on one side of it", ALinesNamesStayOnOneSideOfIt),
    ("a name is not put across another line from its station", ANameIsNotPutAcrossAnotherLineFromItsStation),
    ("names are left out only when they cannot be read", NamesAreLeftOutOnlyWhenTheyCannotBeRead),
    ("a label side the user picked is kept", ALabelSideTheUserPickedIsKept),
    ("both renderers keep names readable", BothRenderersKeepNamesReadable),
    ("portable snapshot is immutable and revision ignores export time", PortableSnapshotIsImmutableAndRevisionIgnoresExportTime),
    ("portable snapshot JSON preserves the exporter schema", PortableSnapshotJsonPreservesExporterSchema),
    ("portable geographic renderer matches desktop route semantics", PortableGeographicRendererMatchesDesktopRouteSemantics),
    ("portable schematic anneal is deterministic valid XML", PortableSchematicAnnealIsDeterministicValidXml),
    ("portable schematic collapses mirrored out-and-back route chains", PortableSchematicCollapsesMirroredOutAndBackRouteChains),
    ("in-game route corners match the desktop rounding bound", InGameRouteCornersMatchTheDesktopRoundingBound),
    ("portable labels use collision-aware candidate positions", PortableLabelsUseCollisionAwareCandidatePositions),
    ("portable schematic anneal handles 200 stations within budget", PortableSchematicAnnealHandlesTwoHundredStationsWithinBudget),
    ("portable empty snapshot exports and renders safely", PortableEmptySnapshotExportsAndRendersSafely),
    ("in-game preview render profiles keep stable defaults", InGamePreviewRenderProfilesKeepStableDefaults),
    ("portable renderer emits CJK-capable font fallbacks", PortableRendererEmitsCjkCapableFontFallbacks),
    ("portable renderer keeps stations and labels inside map frame", PortableRendererKeepsStationsAndLabelsInsideMapFrame),
    ("portable schematic keeps single-family networks on the stable preview canvas", PortableSchematicKeepsSingleFamilyNetworksOnStablePreviewCanvas),
    ("in-game preview profiles contain extreme aspect networks", InGamePreviewProfilesContainExtremeAspectNetworks),
    ("SVG snapshot writer keeps latest stable and snapshots unique", SvgSnapshotWriterKeepsLatestStableAndSnapshotsUnique),
    ("in-game preview UI avoids unsupported mixed-unit calc", InGamePreviewUiAvoidsUnsupportedMixedUnitCalc),
    ("in-game preview defaults to geographic and inherits the game font", InGamePreviewDefaultsToGeographicAndInheritsGameFont),
    ("in-game preview honors the mod interface language override", InGamePreviewHonorsModInterfaceLanguageOverride),
    ("in-game preview uses game-style buttons and toggles", InGamePreviewUsesGameStyleButtonsAndToggles),
    ("in-game preview uses Coherent-compatible mouse dragging", InGamePreviewUsesCoherentCompatibleMouseDragging),
    ("in-game preview zooms through the SVG viewBox", InGamePreviewZoomsThroughSvgViewBox),
    ("in-game preview wheel zoom anchors to the cursor", InGamePreviewWheelZoomAnchorsToCursor),
    ("portable renderer localizes sheet title and legend header", PortableRendererLocalizesSheetTitleAndLegendHeader),
    ("same-name different-color lines stay separate routes", SameNameDifferentColorLinesStaySeparateRoutes),
    ("exporter resolves auto-named route names from route numbers", ExporterResolvesAutoNamedRouteNames),
    ("portable anneal spends leftover budget on restarts for small networks", PortableAnnealSpendsLeftoverBudgetOnRestarts),
    ("portable renderer hides bracketed default asset names", PortableRendererHidesBracketedDefaultAssetNames),
    ("in-game preview passes the sheet language to the renderer", InGamePreviewPassesSheetLanguageToRenderer),
    ("in-game preview gives subtle schematic Viewer guidance", InGamePreviewGivesSubtleSchematicViewerGuidance),
    ("in-game preview coalesces redundant render work", InGamePreviewCoalescesRedundantRenderWork),
    ("in-game preview publishes categorized runtime telemetry", InGamePreviewPublishesCategorizedRuntimeTelemetry),
    ("in-game preview render cache is bounded LRU", InGamePreviewRenderCacheIsBoundedLru),
    ("closing in-game preview cancels pending visual work", ClosingInGamePreviewCancelsPendingVisualWork),
    ("layout score reports clean metrics for octilinear corner", LayoutScoreReportsCleanMetricsForOctilinearCorner),
    ("layout override loader builds default sidecar path", LayoutOverrideLoaderBuildsDefaultSidecarPath),
    ("layout overrides move station markers and routes", LayoutOverridesMoveStationMarkersAndRoutes),
    ("layout overrides move station labels independently", LayoutOverridesMoveStationLabelsIndependently),
    ("layout overrides hide station labels", LayoutOverridesHideStationLabels),
    ("layout overrides ignore disabled station overrides", LayoutOverridesIgnoreDisabledStationOverrides),
    ("layout override icons round-trip and render", LayoutOverrideIconsRoundTripAndRender),
    ("disabled layout override icons stay hidden", DisabledLayoutOverrideIconsStayHidden),
    ("canonical schematic network selects service family route", CanonicalSchematicNetworkSelectsServiceFamilyRoute),
    ("canonical schematic network records exact shared edges", CanonicalSchematicNetworkRecordsExactSharedEdges),
    ("canonical schematic network records geometry corridor hints", CanonicalSchematicNetworkRecordsGeometryCorridorHints),
    ("schematic-v2 detects geometry shared corridor for skip-stop service", SchematicV2DetectsGeometrySharedCorridorForSkipStopService),
    ("schematic-v2 reconstructs follower route chain with pass-through nodes", SchematicV2ReconstructsFollowerRouteChainWithPassThroughNodes),
    ("schematic-v2 materializes route guide as parallel corridor", SchematicV2MaterializesRouteGuideAsParallelCorridor),
    ("schematic-v2 shared corridor is stable across size presets", SchematicV2SharedCorridorIsStableAcrossSizePresets),
    ("schematic-v2 renders express stripe on parallel corridor", SchematicV2RendersExpressStripeOnParallelCorridor),
    ("schematic-v2 normalizes canonical backtracking route chains", SchematicV2NormalizesCanonicalBacktrackingRouteChains),
    ("schematic-v2 straightens zigzag terminal tails", SchematicV2StraightensZigzagTerminalTails),
    ("schematic-v2 does not mistake single crossings for shared corridors", SchematicV2DoesNotMistakeSingleCrossingsForSharedCorridors),
    ("schematic-v2 does not render parallel corridor for single crossing", SchematicV2DoesNotRenderParallelCorridorForSingleCrossing),
    ("schematic-v2 does not merge non-shared lines", SchematicV2DoesNotMergeNonSharedLines),
    ("schematic-v2 leaves geographic unaffected", SchematicV2LeavesGeographicUnaffected),
    ("intercity geometry clips outside tails without changing city bounds", IntercityGeometryClipsOutsideTailsWithoutChangingCityBounds),
    ("intercity geometry preserves route order and emits continuation", IntercityGeometryPreservesRouteOrderAndEmitsContinuation),
    ("intercity geometry handles routes through both city boundaries", IntercityGeometryHandlesRoutesThroughBothCityBoundaries),
    ("intercity projection uses one uniform scale", IntercityProjectionUsesOneUniformScale),
    ("intercity outside tails do not change projected city geometry", IntercityOutsideTailsDoNotChangeProjectedCityGeometry),
    ("intercity rail pattern emits equal explicit marks", IntercityRailPatternEmitsEqualExplicitMarks),
    ("intercity railway stays visually subordinate to metro routes", IntercityRailwayStaysVisuallySubordinateToMetroRoutes),
    ("passenger rail classifier accepts train line prefab evidence", PassengerRailClassifierAcceptsTrainLinePrefabEvidence),
    ("passenger rail classifier accepts passenger vehicle evidence", PassengerRailClassifierAcceptsPassengerVehicleEvidence),
    ("passenger rail classifier accepts TrainStop fallback evidence", PassengerRailClassifierAcceptsTrainStopFallbackEvidence),
    ("passenger rail classifier gives cargo evidence exclusion priority", PassengerRailClassifierGivesCargoEvidenceExclusionPriority),
    ("passenger intercity collector remains hidden and default off", PassengerIntercityCollectorRemainsHiddenAndDefaultOff),
    ("intercity renderers keep rail hidden and geographic-only", IntercityRenderersKeepRailHiddenAndGeographicOnly),
    ("desktop geographic renders clipped passenger railway style", DesktopGeographicRendersClippedPassengerRailwayStyle),
    ("portable geographic matches passenger railway clipping semantics", PortableGeographicMatchesPassengerRailwayClippingSemantics),
    ("intercity renderers share explicit rail pattern tokens", IntercityRenderersShareExplicitRailPatternTokens),
    ("intercity legends use parallel transport-mode groups", IntercityLegendsUseParallelTransportModeGroups),
    ("intercity renderers omit outside-city continuation arrows", IntercityRenderersOmitOutsideCityContinuationArrows),
    ("old JSON without pathPoints still renders", OldJsonWithoutPathPointsStillRenders),
    ("geographic uses pathPoints when enabled", GeographicUsesPathPointsWhenEnabled),
    ("pathPoints de-duplication normalizes consecutive duplicates", PathPointsDeduplicationNormalizesConsecutiveDuplicates),
    ("renderer removes duplicate path points without mutating document", RendererRemovesDuplicatePathPoints),
    ("renderer simplifies nearly-collinear path points", RendererSimplifiesNearlyCollinearPathPoints),
    ("renderer preserves first and last path points", RendererPreservesFirstAndLastPathPoints),
    ("renderer splits suspicious path point jumps", RendererSplitsSuspiciousPathPointJumps),
    ("parallel corridor offset is off by default", ParallelCorridorOffsetIsOffByDefault),
    ("parallel corridor offset separates overlapping lines", ParallelCorridorOffsetSeparatesOverlappingLines),
    ("parallel corridor offset centers three shared services", ParallelCorridorOffsetCentersThreeSharedServices),
    ("parallel corridor offset detects reverse direction sharing", ParallelCorridorOffsetDetectsReverseDirectionSharing),
    ("parallel corridor offset ignores nearby non-overlapping segments", ParallelCorridorOffsetIgnoresNearbyNonOverlappingSegments),
    ("parallel corridor offset tapers at stations", ParallelCorridorOffsetTapersAtStations),
    ("service family merge combines Chinese service variants", ServiceFamilyMergeCombinesChineseServiceVariants),
    ("service family merge keeps different lines separate", ServiceFamilyMergeKeepsDifferentLinesSeparate),
    ("service family merge supports English bracket variants", ServiceFamilyMergeSupportsEnglishBracketVariants),
    ("service family merge chooses densest path as primary", ServiceFamilyMergeChoosesDensestPathAsPrimary),
    ("service family legend shows variant stop patterns", ServiceFamilyLegendShowsVariantStopPatterns),
    ("shared corridor style is off by default", SharedCorridorStyleIsOffByDefault),
    ("shared corridor style builds one continuous run", SharedCorridorStyleBuildsOneContinuousRun),
    ("shared corridor style ignores nearby non-overlapping families", SharedCorridorStyleIgnoresNearbyNonOverlappingFamilies),
    ("shared corridor style detects reverse direction sharing", SharedCorridorStyleDetectsReverseDirectionSharing),
    ("shared corridor style ends when family set changes", SharedCorridorStyleEndsWhenFamilySetChanges),
    ("shared corridor style skips three-family corridors", SharedCorridorStyleSkipsThreeFamilyCorridors),
    ("shared corridor style ignores same-family variants", SharedCorridorStyleIgnoresSameFamilyVariants),
    ("geographic corridor pipeline keeps single family continuous", GeographicCorridorPipelineKeepsSingleFamilyContinuous),
    ("geographic corridor pipeline keeps normal stroke width consistent", GeographicCorridorPipelineKeepsNormalStrokeWidthConsistent),
    ("shared corridor style merges near-touching runs", SharedCorridorStyleMergesNearTouchingRuns),
    ("corridor style widths use normalized tokens", CorridorStyleWidthsUseNormalizedTokens),
    ("station markers use readable white fill", StationMarkersUseReadableWhiteFill),
    ("station route anchoring projects ordinary stations to route segments", StationRouteAnchoringProjectsOrdinaryStationsToRouteSegments),
    ("station route anchoring falls back when route is too far", StationRouteAnchoringFallsBackWhenRouteIsTooFar),
    ("station route anchoring prefers segment projection over path point", StationRouteAnchoringPrefersSegmentProjectionOverPathPoint),
    ("station route anchoring averages close interchange anchors", StationRouteAnchoringAveragesCloseInterchangeAnchors),
    ("station route anchoring rejects spread-out interchange anchors", StationRouteAnchoringRejectsSpreadOutInterchangeAnchors),
    ("station route anchoring shares marker and label anchor metadata", StationRouteAnchoringSharesMarkerAndLabelAnchorMetadata),
    ("express stripe does not change base route width", ExpressStripeDoesNotChangeBaseRouteWidth),
    ("shared corridor express conflict writes skip marker", SharedCorridorExpressConflictWritesSkipMarker),
    ("express center stripe marks express family", ExpressCenterStripeMarksExpressFamily),
    ("express center stripe ignores ordinary family", ExpressCenterStripeIgnoresOrdinaryFamily),
    ("size presets map to expected dimensions", SizePresetsMapToExpectedDimensions),
    ("export directory resolver falls back to documents", ExportDirectoryResolverFallsBackToDocuments),
    ("export directory resolver supports common presets", ExportDirectoryResolverSupportsCommonPresets),
    ("export directory resolver accepts quoted custom paths", ExportDirectoryResolverAcceptsQuotedCustomPaths),
    ("export directory resolver keeps relative paths inside default export folder", ExportDirectoryResolverKeepsRelativePathsInsideDefaultFolder),
    ("snapshot path builder uses city slug and shared timestamp", SnapshotPathBuilderUsesCitySlugAndSharedTimestamp),
    ("snapshot path builder falls back to unnamed city", SnapshotPathBuilderFallsBackToUnnamedCity),
    ("snapshot path builder sanitizes invalid Windows filename characters", SnapshotPathBuilderSanitizesInvalidWindowsFilenameCharacters),
    ("snapshot path builder keeps latest paths stable and snapshots unique", SnapshotPathBuilderKeepsLatestPathsStableAndSnapshotsUnique),
    ("Bezier sampling helper returns stable curve points", BezierSamplingHelperReturnsStableCurvePoints),
    ("path point source fallback metadata loads", PathPointSourceFallbackMetadataLoads),
    ("generic station name detection covers default names", GenericStationNameDetectionCoversDefaultNames),
    ("station label classifier separates asset defaults from user names", StationLabelClassifierSeparatesAssetDefaultsFromUserNames),
    ("virtual transfer hints are opt-in and ignore default asset names", VirtualTransferHintsAreOptInAndIgnoreDefaultAssetNames),
    ("crowded label hiding removes low priority labels only", CrowdedLabelHidingRemovesLowPriorityLabels),
    ("missing fields use documented fallbacks", MissingFieldsUseFallbacks),
    ("missing station references report a clear validation issue", MissingStationReferencesReportClearly),
    ("empty networks and empty lines do not crash", EmptyNetworksAndEmptyLinesDoNotCrash),
    ("geometry cache keeps repeat and override renders identical", GeometryCacheKeepsRepeatAndOverrideRendersIdentical),
    ("desktop Viewer and in-game Mod use independent version trains", DesktopViewerAndModUseIndependentVersionTrains),
    ("Viewer persists fit-window preview and save format defaults", ViewerPersistsFitWindowPreviewAndSaveFormatDefaults),
    ("Viewer export ships bundled CJK font resources", ViewerExportShipsBundledCjkFontResources),
    ("Viewer PNG export falls back to bundled CJK fonts", ViewerPngExportFallsBackToBundledCjkFonts),
    ("PNG export writes a decodable image at SVG size", PngExportWritesDecodableImageAtSvgSize),
    ("PDF export writes a vector document", PdfExportWritesVectorDocument)
];

public static int RunAll()
{
    int failed = 0;
    foreach ((string name, Action test) in tests)
    {
        try
        {
            test();
            Console.WriteLine($"PASS {name}");
        }
        catch (Exception ex)
        {
            failed++;
            Console.Error.WriteLine($"FAIL {name}: {ex.Message}");
        }
    }

    return failed == 0 ? 0 : 1;
}

static void AllSamplesLoadAndRender(IEnumerable<SampleExpectation> samples)
{
    foreach (SampleExpectation sample in samples)
    {
        RenderedSample rendered = LoadAndRenderSample(sample.FileName);
        Assert(rendered.LoadResult.IsValid, $"{sample.FileName}: {string.Join(Environment.NewLine, rendered.LoadResult.Errors)}");
        AssertValidSvg(rendered.Xml, sample.FileName);
        AssertSvgContains(rendered.Svg, $"{sample.CityName} Metro", sample.FileName);

        foreach (string expectedText in sample.ExpectedText)
        {
            AssertSvgContains(rendered.Svg, expectedText, sample.FileName);
        }

        IReadOnlyList<XElement> routes = GetRouteElements(rendered.Xml);
        Assert(routes.Count == sample.ExpectedRouteCount, $"{sample.FileName}: expected {sample.ExpectedRouteCount} route polylines but found {routes.Count}.");
        AssertEveryRenderableLineHasRoute(rendered.Document, routes, sample.FileName);
        AssertLegendDoesNotCoverRoutes(rendered.Xml, routes, sample.FileName);

        bool hasInterchange = rendered.Xml
            .Descendants()
            .Any(element => element.Name.LocalName == "circle"
                && ((string?)element.Attribute("class"))?.Contains("station interchange", StringComparison.Ordinal) == true
                && ReadDouble(element.Attribute("r")) >= 9);
        Assert(hasInterchange == sample.ExpectInterchange, $"{sample.FileName}: interchange marker expectation did not match.");
    }
}

static void MissingFieldsUseFallbacks()
{
    RenderedSample rendered = LoadAndRenderSample("sample-metro-missing-fields.json");

    Assert(rendered.Document.City?.Name == "Unnamed City", "Missing city name did not fall back to 'Unnamed City'.");
    Assert(rendered.Document.Network?.Stations?[0].Name == "Station 1", "First missing station name did not fall back to 'Station 1'.");
    Assert(rendered.Document.Network?.Stations?[2].Name == "Station 3", "Blank station name did not fall back to 'Station 3'.");
    Assert(rendered.Document.Network?.Lines?[0].Color == "#D71920", "Missing line color did not use the first palette color.");
    Assert(rendered.Document.Network?.Lines?[1].Name == "Line 2", "Missing line name did not fall back to 'Line 2'.");
    Assert(rendered.Document.Network?.Lines?[1].Mode == "metro", "Missing line mode did not fall back to 'metro'.");
    Assert(rendered.LoadResult.Warnings.Any(warning => warning.Contains("Missing station reference", StringComparison.Ordinal)), "Missing station reference was not reported.");
}

static void LegendSortsNumericLineNamesNaturally()
{
    MetroExportDocument document = new()
    {
        City = new CityInfo { Name = "Legend City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "Station A",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_10", "line_2", "line_airport", "line_1", "line_8"]
                },
                new MetroStation
                {
                    Id = "station_b",
                    Name = "Station B",
                    Position = new MetroPosition { X = 100, Z = 100 },
                    Lines = ["line_10", "line_2", "line_airport", "line_1", "line_8"]
                }
            ],
            Lines =
            [
                new MetroLine { Id = "line_10", Name = "10号线", Color = "#D71920", Stops = ["station_a", "station_b"] },
                new MetroLine { Id = "line_2", Name = "2号线", Color = "#0072BC", Stops = ["station_a", "station_b"] },
                new MetroLine { Id = "line_airport", Name = "Airport Express", Color = "#00A651", Stops = ["station_a", "station_b"] },
                new MetroLine { Id = "line_1", Name = "1号线", Color = "#F7941D", Stops = ["station_a", "station_b"] },
                new MetroLine { Id = "line_8", Name = "Metro Line 8", Color = "#92278F", Stops = ["station_a", "station_b"] }
            ]
        }
    };

    SvgRenderResult renderResult = new MetroSvgRenderer().Render(document);
    XDocument xml = XDocument.Parse(renderResult.Svg);
    XElement legend = xml
        .Descendants()
        .First(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "legend");
    List<string> labels = legend
        .Descendants()
        .Where(element => element.Name.LocalName == "text" && ((string?)element.Attribute("class")) == "legend-label")
        .Select(element => element.Value)
        .ToList();

    Assert(labels.SequenceEqual(["1号线", "2号线", "Metro Line 8", "10号线", "Airport Express"]), $"Legend order was not natural: {string.Join(", ", labels)}.");
}

static void RendererBuildsStableDiagramTitleFallbacks()
{
    MetroExportDocument placeholderDocument = CreateMinimalDocument("CS2 Metro Export");
    XDocument placeholderXml = XDocument.Parse(new MetroSvgRenderer().Render(placeholderDocument).Svg);

    string placeholderTitle = placeholderXml.Root?.Element(placeholderXml.Root.Name.Namespace + "title")?.Value ?? string.Empty;
    Assert(placeholderTitle == "CS2 Metro Diagram", $"Placeholder city title was unexpected: {placeholderTitle}");
    Assert(!placeholderXml.ToString().Contains("CS2 Metro Export Metro", StringComparison.Ordinal), "Placeholder title still repeated the export label.");

    MetroExportDocument unnamedDocument = CreateMinimalDocument(" ");
    XDocument unnamedXml = XDocument.Parse(new MetroSvgRenderer().Render(unnamedDocument).Svg);
    string unnamedTitle = unnamedXml.Root?.Element(unnamedXml.Root.Name.Namespace + "title")?.Value ?? string.Empty;
    Assert(unnamedTitle == "Unnamed City Metro Diagram", $"Unnamed city title was unexpected: {unnamedTitle}");
}

static void TransitMapStyleAddsOfficialMapFraming()
{
    MetroExportDocument document = CreateMinimalDocument("Frame City");
    SvgRenderOptions options = new()
    {
        MapStyle = SvgMapStyle.TransitMap,
        Width = 1400,
        Height = 900,
        LegendWidth = 240
    };

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);

    Assert((string?)xml.Root?.Attribute("data-map-style") == "transit-map", "Transit-map style did not mark the SVG root.");
    Assert(xml.Descendants().Any(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "transit-map-header"), "Transit-map style did not render the header band.");
    XElement legend = xml.Descendants().First(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "legend");
    Assert((string?)legend.Attribute("data-legend-placement") == "bottom", "Transit-map style did not move the legend to the bottom key panel.");
    Assert(xml.Descendants().Any(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "route-badges"), "Transit-map style did not render route badges.");
    Assert(xml.ToString().Contains("Transport System Map", StringComparison.Ordinal), "Transit-map style did not render the English map subtitle.");
    Assert(xml.ToString().Contains("Key to lines and symbols", StringComparison.Ordinal), "Transit-map style did not render the bottom key caption.");
    AssertValidSvg(xml, "transit-map framed SVG");
}

static void TransitMapHeaderIncludesCityNameWhenAvailable()
{
    MetroExportDocument document = CreateMinimalDocument("肇庆");
    SvgRenderOptions options = new()
    {
        MapStyle = SvgMapStyle.TransitMap,
        Width = 1400,
        Height = 900,
        LegendWidth = 240
    };

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);

    Assert(xml.Descendants().Any(element => element.Name.LocalName == "text" && element.Value == "肇庆线网示意图"), "Transit-map header did not include the Chinese city name in the main title.");
    AssertValidSvg(xml, "transit-map city header SVG");
}

static void TransitMapStyleKeepsStandardStyleUnchanged()
{
    MetroExportDocument document = CreateMinimalDocument("Standard City");
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document).Svg);

    Assert((string?)xml.Root?.Attribute("data-map-style") == "standard", "Standard style root marker was unexpected.");
    Assert(!xml.Descendants().Any(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "transit-map-header"), "Standard style unexpectedly rendered the transit-map header.");
    XElement legend = xml.Descendants().First(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "legend");
    Assert(legend.Attribute("data-legend-placement") is null, "Standard style unexpectedly moved the legend to the bottom key panel.");
    Assert(!xml.Descendants().Any(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "route-badges"), "Standard style unexpectedly rendered route badges.");
    AssertValidSvg(xml, "standard framed SVG");
}

static void SchematicProductLayoutHonorsExplicitStandardStyle()
{
    MetroExportDocument document = CreateMinimalDocument("Explicit Standard City");
    SvgRenderOptions options = new()
    {
        LayoutMode = SvgLayoutMode.SchematicMap,
        MapStyle = SvgMapStyle.Standard,
        Width = 1200,
        Height = 800
    };

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);

    Assert((string?)xml.Root?.Attribute("data-map-style") == "standard", "Schematic product layout ignored explicit standard map style.");
    Assert(!xml.Descendants().Any(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "transit-map-header"), "Schematic product layout rendered a transit header despite explicit standard style.");
    AssertValidSvg(xml, "schematic explicit standard SVG");
}

static void SchematicProductLayoutHonorsDisabledServiceFamilyMerge()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10_express", "10号线（特快）", ["station_airport", "station_sports"], GeneratePathPoints(8, 0)),
        new ServiceLineSpec("line_10_local", "10号线（站站停）", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(12, 0)));
    SvgRenderOptions options = new()
    {
        LayoutMode = SvgLayoutMode.SchematicMap,
        MapStyle = SvgMapStyle.Standard,
        Width = 1200,
        Height = 800,
        EnableServiceFamilyMerge = false
    };

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    IReadOnlyList<XElement> routes = GetRouteElements(xml);

    Assert(routes.Count == 2, $"Disabled service-family merge should render two routes, but found {routes.Count}.");
    Assert(routes.All(route => ReadInt(route.Attribute("data-display-family-member-count")) == 1), "Disabled service-family merge still emitted a merged display family.");
    AssertValidSvg(xml, "schematic disabled family merge SVG");
}

static void TransitMapLegendExplainsExpressMarker()
{
    MetroExportDocument document = CreateSchematicV2ServiceVariantSimplificationDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 980,
        height: 620,
        legendWidth: 220,
        mapStyle: SvgMapStyle.TransitMap);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);

    Assert(xml.Descendants().Any(element => (string?)element.Attribute("data-legend-express-marker") == "white-center-stripe"), "Transit-map legend did not draw the express center stripe sample.");
    Assert(xml.Descendants().Any(element => element.Value.Contains("Express / skip-stop marker", StringComparison.Ordinal)), "Transit-map legend did not explain the express center stripe.");
    AssertValidSvg(xml, "transit-map express legend SVG");
}

static void TransitMapLegendExplainsStationHierarchy()
{
    MetroExportDocument document = CreateMinimalDocument("Hierarchy City");
    SvgRenderOptions options = new()
    {
        LayoutMode = SvgLayoutMode.SchematicMap,
        MapStyle = SvgMapStyle.TransitMap,
        Width = 1400,
        Height = 900,
        LegendWidth = 240
    };

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);

    Assert(xml.Descendants().Any(element => (string?)element.Attribute("data-legend-symbol") == "station"), "Transit-map legend did not include an ordinary station symbol.");
    Assert(xml.Descendants().Any(element => (string?)element.Attribute("data-legend-symbol") == "terminal"), "Transit-map legend did not include a terminal symbol.");
    Assert(xml.Descendants().Any(element => (string?)element.Attribute("data-legend-symbol") == "transfer"), "Transit-map legend did not include a transfer symbol.");
    Assert(xml.Descendants().Any(element => (string?)element.Attribute("data-station-terminal") == "true"), "Transit-map station layer did not mark terminal stations.");
    Assert(xml.Descendants().Any(element => (string?)element.Attribute("data-label-terminal") == "true"), "Transit-map label layer did not mark terminal labels.");
    AssertValidSvg(xml, "transit-map station hierarchy legend SVG");
}

static void TransitMapRouteBadgesAvoidPlacedLabels()
{
    MetroExportDocument document = CreateTransitMapBadgeCollisionDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 980,
        height: 620,
        legendWidth: 220,
        mapStyle: SvgMapStyle.TransitMap);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    IReadOnlyList<XElement> badges = xml
        .Descendants()
        .Where(element => element.Name.LocalName == "g" && (string?)element.Attribute("class") == "route-badge")
        .ToList();

    Assert(xml.Descendants().Any(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "route-badges"), "Transit-map route badge layer was not rendered.");
    Assert(badges.All(badge => ReadDouble(badge.Attribute("data-route-badge-placement-score")) < 5000), "A route badge was placed despite severe station-label collision.");
    AssertValidSvg(xml, "transit-map route badge collision SVG");
}

static void TransitMapRouteBadgesAvoidEachOther()
{
    MetroExportDocument document = CreateTransitMapBadgeCollisionDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 980,
        height: 620,
        legendWidth: 220,
        mapStyle: SvgMapStyle.TransitMap);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    List<TestRect> badgeBoxes = GetRouteBadgeBoxes(xml).ToList();

    for (int i = 0; i < badgeBoxes.Count; i++)
    {
        for (int j = i + 1; j < badgeBoxes.Count; j++)
        {
            Assert(!badgeBoxes[i].Overlaps(badgeBoxes[j], padding: 2), $"Route badges overlapped: {badgeBoxes[i].Name} vs {badgeBoxes[j].Name}.");
        }
    }

    AssertValidSvg(xml, "transit-map route badge spacing SVG");
}

static void RendererSanitizesXmlTextValues()
{
    MetroExportDocument document = new()
    {
        City = new CityInfo { Name = "XML <City> & Test" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "Bad <Name> & \u0001 \ud800 End",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_1"]
                },
                new MetroStation
                {
                    Id = "station_b",
                    Name = "正常站",
                    Position = new MetroPosition { X = 100, Z = 100 },
                    Lines = ["line_1"]
                }
            ],
            Lines =
            [
                new MetroLine { Id = "line_1", Name = "1号线 <A&B>", Color = "#D71920", Stops = ["station_a", "station_b"] }
            ]
        }
    };

    SvgRenderResult renderResult = new MetroSvgRenderer().Render(document);
    XDocument xml = XDocument.Parse(renderResult.Svg);
    AssertValidSvg(xml, "XML text sanitization");
    Assert(xml.Descendants().Any(element => element.Value.Contains("Bad <Name> &", StringComparison.Ordinal)), "Escaped station text did not round-trip through XML parsing.");
    Assert(xml.Descendants().Any(element => element.Value.Contains("正常站", StringComparison.Ordinal)), "Unicode station text did not round-trip through XML parsing.");
}

static void SchematicV2PreservesStopOrderAndAdjacency()
{
    MetroExportDocument document = CreateSchematicOverlapDocument(
        new SchematicLineSpec("line_2", "Line 2", ["station_a", "station_b", "station_c"]));

    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, minStationSpacing: 64);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    XElement route = GetRouteElements(xml).Single();
    List<(double X, double Y)> routePoints = SplitPoints((string?)route.RouteGeometryPoints()).ToList();

    Assert((string?)xml.Descendants().First(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "routes").Attribute("data-layout") == "schematic-map", "Schematic-map did not record its layout mode.");
    Assert(routePoints.Count == 3, "Schematic-v2 route did not preserve stop count/order.");
    Assert(Distance(routePoints[0], GetStationCenter(xml, "station_a")) < 0.001, "Schematic-v2 route first point is not station A.");
    Assert(Distance(routePoints[1], GetStationCenter(xml, "station_b")) < 0.001, "Schematic-v2 route second point is not station B.");
    Assert(Distance(routePoints[2], GetStationCenter(xml, "station_c")) < 0.001, "Schematic-v2 route third point is not station C.");
    AssertValidSvg(xml, "schematic-v2 stop order SVG");
}

static void SchematicV2PreservesInterchangeNode()
{
    MetroExportDocument document = CreateSchematicOverlapDocument(
        new SchematicLineSpec("line_2", "Line 2", ["station_a", "station_b"]),
        new SchematicLineSpec("line_8", "Line 8", ["station_c", "station_b"]));

    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, minStationSpacing: 64);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    (double X, double Y) interchange = GetStationCenter(xml, "station_b");

    foreach (XElement route in GetRouteElements(xml))
    {
        Assert(SplitPoints((string?)route.RouteGeometryPoints()).Any(point => Distance(point, interchange) < 0.001), "Schematic-v2 route did not use the shared interchange node.");
    }
}

static void SchematicV2SpacingDoesNotReverseCloseStations()
{
    MetroExportDocument document = CreateCloseSchematicStationDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 700, height: 460, legendWidth: 160, minStationSpacing: 40);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    XElement route = GetRouteElements(xml).Single();
    List<(double X, double Y)> routePoints = SplitPoints((string?)route.RouteGeometryPoints()).ToList();

    Assert(Distance(routePoints[0], GetStationCenter(xml, "station_a")) < 0.001, "Schematic-v2 close station order was reversed at the first stop.");
    Assert(Distance(routePoints[1], GetStationCenter(xml, "station_b")) < 0.001, "Schematic-v2 close station order was reversed at the second stop.");
}

static void SchematicV2ReportsRemainingDenseStationPairs()
{
    MetroExportDocument document = CreateSchematicOverlapDocument(
        new SchematicLineSpec("line_2", "Line 2", ["station_a", "station_b", "station_c"]),
        new SchematicLineSpec("line_8", "Line 8", ["station_d", "station_e", "station_f"]));

    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 700,
        height: 460,
        legendWidth: 160,
        minStationSpacing: 5000);
    SvgRenderResult result = new MetroSvgRenderer().Render(document, options);
    XDocument xml = XDocument.Parse(result.Svg);

    Assert(result.Warnings.Any(warning => warning.Contains("remaining dense station pair details", StringComparison.Ordinal)), "Schematic-v2 warning did not include dense pair details.");
    Assert(xml.Descendants().Any(element => element.Name.LocalName == "circle"
        && (string?)element.Attribute("data-schematic-v2-dense-station") == "true"), "Schematic-v2 station markers did not expose dense station debug attributes.");
    AssertValidSvg(xml, "schematic-v2 dense station diagnostics SVG");
}

static void SchematicV2RelaxesSharpDetourStation()
{
    MetroExportDocument document = new()
    {
        City = new CityInfo { Name = "Sharp Detour City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation { Id = "station_a", Name = "A", Position = new MetroPosition { X = 0, Z = 0 }, Lines = ["line_3"] },
                new MetroStation { Id = "station_b", Name = "B", Position = new MetroPosition { X = 120, Z = -110 }, Lines = ["line_3"] },
                new MetroStation { Id = "station_c", Name = "C", Position = new MetroPosition { X = -320, Z = -30 }, Lines = ["line_3"] },
                new MetroStation { Id = "station_d", Name = "D", Position = new MetroPosition { X = -520, Z = 120 }, Lines = ["line_3"] }
            ],
            Lines =
            [
                new MetroLine { Id = "line_3", Name = "Line 3", Color = "#D71920", Stops = ["station_a", "station_b", "station_c", "station_d"] }
            ]
        }
    };

    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 760, height: 520, legendWidth: 180);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    XElement route = GetRouteElements(xml).Single();
    List<(double X, double Y)> routePoints = SplitPoints((string?)route.RouteGeometryPoints()).ToList();

    Assert(routePoints.Count == 4, "Sharp detour route did not preserve the stop count.");
    double detourRatio = (Distance(routePoints[0], routePoints[1]) + Distance(routePoints[1], routePoints[2])) / Math.Max(1, Distance(routePoints[0], routePoints[2]));
    double turnAngle = CalculateTurnAngleDegrees(routePoints[0], routePoints[1], routePoints[2]);
    Assert(detourRatio < 1.55 || turnAngle >= 58, $"Schematic-v2 kept a sharp detour: ratio={detourRatio:0.###}, angle={turnAngle:0.###}.");
    AssertValidSvg(xml, "schematic-v2 sharp detour relaxation SVG");
}

static void SchematicV2UsesTopologyRichFamilyVariantForSharedCorridors()
{
    MetroExportDocument document = CreateSchematicV2SharedCorridorDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 900, height: 560, legendWidth: 220);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);

    XElement line10 = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "10号线");
    List<(double X, double Y)> points = SplitPoints((string?)line10.RouteGeometryPoints()).ToList();

    Assert((string?)line10.Attribute("data-line-id") == "line_10_local", "Schematic-v2 did not render the topology-rich 10号线 service variant.");
    Assert(points.Any(point => Distance(point, GetStationCenter(xml, "station_shared_start")) < 0.001), "Schematic-v2 10号线 route skipped the shared corridor start station.");
    Assert(points.Any(point => Distance(point, GetStationCenter(xml, "station_shared_end")) < 0.001), "Schematic-v2 10号线 route skipped the shared corridor end station.");
}

static void SchematicV2PreservesSharedCorridorEdge()
{
    MetroExportDocument document = CreateSchematicV2SharedCorridorDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 900, height: 560, legendWidth: 220);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    (double X, double Y) sharedStart = GetStationCenter(xml, "station_shared_start");
    (double X, double Y) sharedEnd = GetStationCenter(xml, "station_shared_end");

    XElement line2 = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "2号线");
    XElement line10 = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "10号线");

    Assert(ContainsAdjacentSegment(SplitPoints((string?)line2.RouteGeometryPoints()).ToList(), sharedStart, sharedEnd), "2号线 did not preserve the shared corridor adjacency.");
    Assert(ContainsAdjacentSegment(SplitPoints((string?)line10.RouteGeometryPoints()).ToList(), sharedStart, sharedEnd), "10号线 did not preserve the shared corridor adjacency.");
    AssertValidSvg(xml, "schematic-v2 shared corridor SVG");
}

static void SchematicV2SharedEdgeGuidesDoNotInjectNeighboringBranchStations()
{
    MetroExportDocument document = CreateSchematicV2BranchingSharedEdgeDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 980, height: 620, legendWidth: 220);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);

    XElement line3 = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 3");
    List<(double X, double Y)> line3Points = SplitPoints((string?)line3.RouteGeometryPoints()).ToList();
    (double X, double Y) sharedStart = GetStationCenter(xml, "station_shared_start");
    (double X, double Y) sharedEnd = GetStationCenter(xml, "station_shared_end");
    (double X, double Y) line4Before = GetStationCenter(xml, "station_line4_before");
    (double X, double Y) line4After = GetStationCenter(xml, "station_line4_after");

    Assert(ContainsAdjacentSegment(line3Points, sharedStart, sharedEnd), "Line 3 did not preserve the actual shared edge.");
    Assert(!line3Points.Any(point => Distance(point, line4Before) < 0.001), "Line 3 route guide incorrectly injected Line 4's preceding branch station.");
    Assert(!line3Points.Any(point => Distance(point, line4After) < 0.001), "Line 3 route guide incorrectly injected Line 4's following branch station.");
    IReadOnlyList<XElement> singleEdgeOverlays = GetSchematicV2ParallelCorridorElements(xml)
        .Where(element => (string?)element.Attribute("data-schematic-v2-parallel-corridor-source") == "exact-shared-platform")
        .ToList();
    Assert(singleEdgeOverlays.Count == 2, $"A single shared edge should render two exact shared platform overlays, found {singleEdgeOverlays.Count}.");
    Assert(singleEdgeOverlays.All(element => int.TryParse((string?)element.Attribute("data-schematic-v2-shared-corridor-point-count"), out int count) && count == 2), "Single-edge exact shared platform overlays should report two corridor points.");
    AssertValidSvg(xml, "schematic-v2 shared edge branch guard SVG");
}

static void SchematicV2RendersExactSharedPlatformCorridors()
{
    MetroExportDocument document = CreateSchematicV2ExactSharedPlatformDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 980, height: 620, legendWidth: 220);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    IReadOnlyList<XElement> platformCorridors = GetSchematicV2ParallelCorridorElements(xml)
        .Where(element => (string?)element.Attribute("data-schematic-v2-parallel-corridor-source") == "exact-shared-platform")
        .ToList();

    Assert(platformCorridors.Count == 2, $"Expected two exact shared platform overlays, but found {platformCorridors.Count}.");
    Assert(platformCorridors.Select(element => (string?)element.Attribute("data-display-family-key")).OrderBy(value => value).SequenceEqual(["Line 3", "Line 4"]), "Exact shared platform overlays were not rendered for both families.");
    Assert(platformCorridors.All(element => (string?)element.Attribute("data-schematic-v2-parallel-platform") == "true"), "Exact shared platform overlays did not carry the platform debug attribute.");
    Assert(platformCorridors.All(element => (string?)element.Attribute("data-schematic-v2-canonical-corridor") == "true"), "Exact shared platform overlays should be marked as canonical corridor output.");
    Assert(platformCorridors.All(element => int.TryParse((string?)element.Attribute("data-schematic-v2-shared-corridor-point-count"), out int count) && count == 3), "Exact shared platform corridor should cover the full three-station shared chain.");
    Assert(!platformCorridors.Any(element => (string?)element.Attribute("data-schematic-v2-route-guide-materialized") == "true"), "Exact shared platform rendering should not claim route-guide materialization.");
    IReadOnlyList<XElement> knockouts = GetSchematicV2ParallelCorridorKnockouts(xml);
    Assert(knockouts.Count == 1, "Exact shared platform corridor should mask duplicate base strokes before drawing platform overlays.");
    double maxOffset = platformCorridors.Max(element => Math.Abs(ReadDouble(element.Attribute("data-schematic-v2-parallel-offset"))));
    double strokeWidth = platformCorridors.Max(element => ReadDouble(element.Attribute("data-schematic-v2-parallel-stroke-width")));
    double visibleEnvelope = strokeWidth + maxOffset * 2;
    double knockoutWidth = ReadDouble(knockouts.Single().Attribute("data-schematic-v2-knockout-width"));
    Assert(knockoutWidth <= visibleEnvelope + 0.001, $"Exact shared platform knockout should stay inside the visible colored lane envelope to avoid white fringes; knockout={knockoutWidth}, envelope={visibleEnvelope}.");
    AssertValidSvg(xml, "schematic-v2 exact shared platform SVG");
}

static void SchematicV2RendersExactSharedEdgeWithExpressFamily()
{
    MetroExportDocument document = CreateSchematicV2ExpressExactSharedEdgeDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 980, height: 620, legendWidth: 220);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    IReadOnlyList<XElement> platformCorridors = GetSchematicV2ParallelCorridorElements(xml)
        .Where(element => (string?)element.Attribute("data-schematic-v2-parallel-corridor-source") == "exact-shared-platform")
        .ToList();

    Assert(platformCorridors.Count == 2, $"Expected two exact shared-edge overlays with an express family, but found {platformCorridors.Count}.");
    List<string?> overlayFamilies = platformCorridors
        .Select(element => (string?)element.Attribute("data-display-family-key"))
        .OrderBy(value => value)
        .ToList();
    Assert(overlayFamilies.ToHashSet(StringComparer.Ordinal).SetEquals(["Line 7", "Line 10"]), $"Exact shared-edge overlays did not include the express and ordinary families: {string.Join(", ", overlayFamilies)}.");
    Assert(platformCorridors.All(element => int.TryParse((string?)element.Attribute("data-schematic-v2-shared-corridor-point-count"), out int count) && count == 2), "Single exact shared-edge overlays should report two corridor points.");

    IReadOnlyList<XElement> expressOverlays = GetExpressMarkerElements(xml)
        .Where(element => (string?)element.Attribute("class") == "express-decoration schematic-v2-parallel-corridor-express"
            && (string?)element.Attribute("data-display-family-key") == "Line 10")
        .ToList();
    Assert(expressOverlays.Count == 1, "Express family exact shared edge should keep its white center stripe on the overlay.");
    AssertValidSvg(xml, "schematic-v2 exact shared edge with express family SVG");
}

static void SchematicV2RendersThreeFamilyExactSharedEdgeVisibly()
{
    MetroExportDocument document = CreateSchematicV2ThreeFamilyExactSharedEdgeDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 980, height: 620, legendWidth: 220);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    IReadOnlyList<XElement> platformCorridors = GetSchematicV2ParallelCorridorElements(xml)
        .Where(element => (string?)element.Attribute("data-schematic-v2-parallel-corridor-source") == "exact-shared-platform")
        .ToList();

    Assert(platformCorridors.Count == 3, $"Expected three exact shared-edge overlays, but found {platformCorridors.Count}.");
    Assert(platformCorridors.All(element => (string?)element.Attribute("data-schematic-v2-shared-corridor-family-count") == "3"), "Three-family exact shared edge did not record the family count.");
    List<double> offsets = platformCorridors
        .Select(element => ReadDouble(element.Attribute("data-schematic-v2-parallel-offset")))
        .OrderBy(value => value)
        .ToList();
    Assert(offsets[0] < 0 && Math.Abs(offsets[1]) < 0.001 && offsets[2] > 0, $"Three-family exact shared edge offsets were not centered: {string.Join(", ", offsets)}.");
    List<double> strokeWidths = platformCorridors
        .Select(element => ReadDouble(element.Attribute("data-schematic-v2-parallel-stroke-width")))
        .Distinct()
        .ToList();
    Assert(strokeWidths.Count == 1, $"Three-family exact shared edge overlays should use one consistent stroke width, found: {string.Join(", ", strokeWidths)}.");
    Assert(GetSchematicV2ParallelCorridorKnockouts(xml).Count == 1, "Three-family exact shared edge should mask duplicate base strokes before drawing platform overlays.");
    AssertValidSvg(xml, "schematic-v2 three-family exact shared edge SVG");
}

static void SchematicV2CollapsesSameNumberBranchPlatformLanes()
{
    MetroExportDocument document = CreateSchematicV2BranchSharedPlatformDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 980, height: 620, legendWidth: 220);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    IReadOnlyList<XElement> platformCorridors = GetSchematicV2ParallelCorridorElements(xml)
        .Where(element => (string?)element.Attribute("data-schematic-v2-parallel-corridor-source") == "exact-shared-platform")
        .ToList();

    Assert(platformCorridors.Count == 2, $"Line 7 and Line 7 Branch should collapse into one visible platform lane beside Line 5, but found {platformCorridors.Count} overlays.");
    Assert(platformCorridors.Any(element =>
        (string?)element.Attribute("data-schematic-v2-visible-lane-family-count") == "2"
        && (string?)element.Attribute("data-schematic-v2-visible-lane-reason") == "same-line-number-same-color"
        && ((string?)element.Attribute("data-schematic-v2-visible-lane-families"))?.Contains("Line 7", StringComparison.Ordinal) == true
        && ((string?)element.Attribute("data-schematic-v2-visible-lane-families"))?.Contains("Line 7 Branch", StringComparison.Ordinal) == true),
        "The shared Line 7 branch segment did not record both families on one visible lane.");
    XElement line7Lane = platformCorridors.Single(element => (string?)element.Attribute("data-schematic-v2-visible-lane-family-count") == "2");
    XElement line5Lane = platformCorridors.Single(element => (string?)element.Attribute("data-display-family-key") == "Line 5");
    double line7Offset = ReadDouble(line7Lane.Attribute("data-schematic-v2-parallel-offset"));
    double line5Offset = ReadDouble(line5Lane.Attribute("data-schematic-v2-parallel-offset"));
    Assert(Math.Abs(line7Offset) < 0.001, $"Collapsed Line 7 platform lane should stay centered on the shared station platform, found offset {line7Offset}.");
    Assert(Math.Abs(line5Offset) > 0.001, $"Single-family Line 5 should be the adjacent visible lane, found offset {line5Offset}.");
    Assert((string?)line7Lane.Attribute("data-schematic-v2-parallel-offset-mode") == "dominant-visible-lane-centered", "Collapsed Line 7 branch platform did not record the dominant centered lane mode.");
    List<(double X, double Y)> line7Points = SplitPoints((string?)line7Lane.RouteGeometryPoints()).ToList();
    Assert(line7Points.Any(point => Distance(point, GetStationCenter(xml, "station_a")) < 0.001)
        && line7Points.Any(point => Distance(point, GetStationCenter(xml, "station_b")) < 0.001),
        "Collapsed Line 7 platform lane should remain anchored to the shared station centers.");
    Assert(GetSchematicV2ParallelCorridorKnockouts(xml).Count == 1, "Collapsed same-number branch platform should still mask duplicate base strokes.");
    AssertValidSvg(xml, "schematic-v2 same-number branch platform SVG");
}

static void SchematicV2OrdersSharedPlatformLanesByContinuationSide()
{
    MetroExportDocument document = CreateSchematicV2SideOrderedSharedPlatformDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 980, height: 620, legendWidth: 220);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    IReadOnlyList<XElement> platformCorridors = GetSchematicV2ParallelCorridorElements(xml)
        .Where(element => (string?)element.Attribute("data-schematic-v2-parallel-corridor-source") == "exact-shared-platform")
        .ToList();

    Assert(platformCorridors.Count == 2, $"Expected two side-ordered shared platform overlays, but found {platformCorridors.Count}.");
    XElement line7 = platformCorridors.Single(element => (string?)element.Attribute("data-display-family-key") == "Line 7");
    XElement line5 = platformCorridors.Single(element => (string?)element.Attribute("data-display-family-key") == "Line 5");
    double line7Offset = ReadDouble(line7.Attribute("data-schematic-v2-parallel-offset"));
    double line5Offset = ReadDouble(line5.Attribute("data-schematic-v2-parallel-offset"));
    double line7AverageY = SplitPoints((string?)line7.RouteGeometryPoints()).Average(point => point.Y);
    double line5AverageY = SplitPoints((string?)line5.RouteGeometryPoints()).Average(point => point.Y);

    Assert(Math.Sign(line7Offset) != Math.Sign(line5Offset), $"Line 7 and Line 5 should receive opposite platform offsets, found {line7Offset} and {line5Offset}.");
    Assert(line7AverageY < line5AverageY, $"Line 7 should stay visually above Line 5 on the shared platform, found average Y values {line7AverageY} and {line5AverageY}.");
    AssertValidSvg(xml, "schematic-v2 side-ordered shared platform SVG");
}

static void SchematicV2DetectsGeometrySharedCorridorForSkipStopService()
{
    MetroExportDocument document = CreateSchematicV2GeometrySharedCorridorDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 980, height: 620, legendWidth: 220);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);

    XElement local = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 2");
    XElement express = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 10");
    (double X, double Y) corridorMid = GetStationCenter(xml, "station_corridor_mid");
    (double X, double Y) corridorMid2 = GetStationCenter(xml, "station_corridor_mid_2");
    (double X, double Y) corridorEnd = GetStationCenter(xml, "station_corridor_end");

    List<(double X, double Y)> localPoints = SplitPoints((string?)local.RouteGeometryPoints()).ToList();
    List<(double X, double Y)> expressPoints = SplitPoints((string?)express.RouteGeometryPoints()).ToList();

    Assert(localPoints.Any(point => Distance(point, corridorMid) < 0.001), "Local corridor route did not include the corridor mid station.");
    Assert(expressPoints.Any(point => Distance(point, corridorMid) < 0.001), "Skip-stop express route did not reuse the shared corridor mid station.");
    Assert(expressPoints.Any(point => Distance(point, corridorMid2) < 0.001), "Skip-stop express route did not reuse the second shared corridor mid station.");
    Assert(ContainsAdjacentSegment(expressPoints, corridorMid, corridorMid2) && ContainsAdjacentSegment(expressPoints, corridorMid2, corridorEnd), "Skip-stop express route did not stay on the shared corridor before diverging.");
}

static void SchematicV2ChoosesCanonicalServiceRouteByStopCount()
{
    MetroExportDocument document = CreateSchematicV2ServiceVariantSimplificationDocument();
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(
        document,
        CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 980, height: 620, legendWidth: 220)).Svg);

    XElement route = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 10");
    List<(double X, double Y)> routePoints = SplitPoints((string?)route.RouteGeometryPoints()).ToList();

    Assert((string?)route.Attribute("data-line-id") == "line_10_local", "Schematic-v2 did not choose the all-stop/local service as the canonical route.");
    Assert(routePoints.Count == 5, "Canonical schematic-v2 route should use the full all-stop service stop count.");
    Assert(routePoints.Any(point => Distance(point, GetStationCenter(xml, "station_b")) < 0.001), "Canonical route skipped station B.");
    Assert(routePoints.Any(point => Distance(point, GetStationCenter(xml, "station_c")) < 0.001), "Canonical route skipped station C.");
    Assert((string?)route.Attribute("data-schematic-v2-canonical-route") == "line_10_local", "Canonical route debug attribute was missing.");
    AssertValidSvg(xml, "schematic-v2 canonical service route SVG");
}

static void SchematicV2HidesExpressVariantGeometry()
{
    MetroExportDocument document = CreateSchematicV2ServiceVariantSimplificationDocument();
    MetroLine expressSource = document.Network!.Lines!.Single(line => line.Id == "line_10_express");
    Assert(expressSource.Stops!.SequenceEqual(["station_a", "station_d", "station_f"]), "Fixture express raw stops were unexpectedly changed.");

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(
        document,
        CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 980, height: 620, legendWidth: 220)).Svg);
    IReadOnlyList<XElement> familyRoutes = GetRouteElements(xml)
        .Where(route => (string?)route.Attribute("data-display-family-key") == "Line 10")
        .ToList();

    Assert(familyRoutes.Count == 1, $"Schematic-v2 should render one canonical Line 10 route, but found {familyRoutes.Count}.");
    Assert(familyRoutes.All(route => (string?)route.Attribute("data-line-id") != "line_10_express"), "Express variant leaked as independent schematic-v2 route geometry.");
    Assert(((string?)familyRoutes.Single().Attribute("data-schematic-v2-hidden-service-variants"))?.Contains("Line 10 (Express)", StringComparison.Ordinal) == true, "Hidden express variant was not recorded in SVG diagnostics.");
}

static void SchematicV2MarksExpressServiceFamilyWithCenterStripe()
{
    MetroExportDocument document = CreateSchematicV2ServiceVariantSimplificationDocument();
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(
        document,
        CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 980, height: 620, legendWidth: 220)).Svg);
    IReadOnlyList<XElement> stripes = GetExpressMarkerElements(xml)
        .Where(element => (string?)element.Attribute("data-display-family-key") == "Line 10")
        .ToList();

    Assert(stripes.Count == 1, $"Schematic-v2 should render one center stripe for the express service family, but found {stripes.Count}.");
    Assert((string?)stripes.Single().Attribute("data-schematic-v2-express-marker") == "white-center-stripe", "Schematic-v2 express marker debug attribute was missing.");
    Assert(GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 10").Attribute("data-schematic-v2-express-service-family") is not null, "Base route did not record express service family metadata.");
    AssertSvgContains(xml.ToString(), ".express-decoration { fill: none;", "Schematic-v2 express marker style");
}

static void SchematicMapAppliesProductMapDefaults()
{
    MetroExportDocument document = CreateSchematicV2ServiceVariantSimplificationDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1200,
        height: 800,
        legendWidth: 240);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);

    Assert((string?)xml.Root?.Attribute("data-map-style") == "transit-map", "Schematic-map should force the transit-map visual frame.");
    Assert((string?)xml.Root?.Attribute("data-transit-map-frame") == "standard", "Schematic-map should keep the standard frame when service variants need a larger key.");
    Assert(xml.Descendants().Any(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "transit-map-header"), "Schematic-map should render the official-map header.");
    Assert(!xml.Descendants().Any(element => element.Name.LocalName == "text" && (string?)element.Attribute("class") == "transit-city"), "Schematic-map should avoid duplicate tiny city subtitles in the header.");

    XElement routes = xml.Descendants().First(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "routes");
    Assert((string?)routes.Attribute("data-layout") == "schematic-map", "Schematic-map did not record its layout mode.");
    Assert(GetRouteElements(xml).Any(route => route.Attribute("data-schematic-v2-canonical-route") is not null), "Schematic-map should use the schematic-v2 canonical route path.");
    Assert(GetExpressMarkerElements(xml).Any(element => (string?)element.Attribute("data-display-family-key") == "Line 10"), "Schematic-map should show express service metadata as a white center stripe by default.");
    Assert(xml.Descendants().Any(element => (string?)element.Attribute("data-legend-service-variant") == "true" && element.Value.Contains("Line 10", StringComparison.Ordinal)), "Schematic-map should summarize service variants in the bottom key.");
    Assert(xml.ToString().Contains("route-badge-label { font: 800 14", StringComparison.Ordinal), "Schematic-map should apply product route badge typography.");
    Assert(xml.Descendants().Where(element => element.Name.LocalName == "circle" && (string?)element.Attribute("class") == "station").Any(element => ReadDouble(element.Attribute("r")) >= 7), "Schematic-map should apply product station marker sizing.");
    AssertValidSvg(xml, "schematic-map product defaults SVG");
}

static void SchematicMapUsesCompactFrameForSmallSimpleNetworks()
{
    MetroExportDocument document = CreateMinimalDocument("Small City");
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1200,
        height: 800,
        legendWidth: 240);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);

    Assert((string?)xml.Root?.Attribute("data-map-style") == "transit-map", "Schematic-map should still use the transit-map frame.");
    Assert((string?)xml.Root?.Attribute("data-transit-map-frame") == "compact", "Small simple schematic-map outputs should use the compact frame.");
    Assert(xml.Descendants().Any(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "transit-map-header"), "Compact frame should still render the transit-map header.");
    Assert(xml.Descendants().Any(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "legend"), "Compact frame should still render the transit-map key.");
    AssertValidSvg(xml, "schematic-map compact frame SVG");
}

static void SchematicMapLinearizesSimpleOrdinaryRouteRuns()
{
    MetroExportDocument document = CreateSchematicMapCurvedOrdinaryRunDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1200,
        height: 800,
        legendWidth: 240);

    SvgRenderResult result = new MetroSvgRenderer().Render(document, options);
    XDocument xml = XDocument.Parse(result.Svg);
    XElement route = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 3");
    List<(double X, double Y)> routePoints = SplitPoints((string?)route.RouteGeometryPoints()).ToList();

    Assert(routePoints.Count >= 4, "Schematic-map linearization fixture should render the complete route.");
    double minY = routePoints.Min(point => point.Y);
    double maxY = routePoints.Max(point => point.Y);
    Assert(maxY - minY <= 0.001, $"Simple ordinary route run was not straightened to a horizontal schematic line; y range was {maxY - minY}.");
    IReadOnlyList<double> segmentLengths = routePoints.Zip(routePoints.Skip(1), (a, b) => Distance(a, b)).ToList();
    Assert(segmentLengths.Max() - segmentLengths.Min() <= options.GridSize, "Simple ordinary route run station spacing was not normalized.");
    Assert(result.Warnings.Any(warning => warning.Contains("schematic-map linearized stations:", StringComparison.Ordinal)
        && !warning.Contains("schematic-map linearized stations: 0", StringComparison.Ordinal)), "Schematic-map linearization diagnostics were not reported.");
    Assert(xml.Descendants().Any(element => (string?)element.Attribute("data-schematic-station-adjustment-reason") == "schematic-map-simple-run-linearization"), "Schematic-map linearization station adjustment metadata was missing.");
    AssertValidSvg(xml, "schematic-map simple run linearization SVG");
}

static void SchematicMapStraightensAnchorBoundedOrdinaryCorridors()
{
    MetroExportDocument document = CreateSchematicMapAnchorBoundedCorridorDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1400,
        height: 900,
        legendWidth: 240);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    (double AX, double AY) = GetStationCenter(xml, "station_a");
    (double BX, double BY) = GetStationCenter(xml, "station_b");
    (double CX, double CY) = GetStationCenter(xml, "station_c");
    (double DX, double DY) = GetStationCenter(xml, "station_d");
    XElement route = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 1");
    List<(double X, double Y)> routePoints = SplitPoints((string?)route.RouteGeometryPoints()).ToList();

    Assert(Math.Abs(BY - AY) <= 0.001, $"First ordinary station was not projected onto the corridor spine; y delta={Math.Abs(BY - AY)}.");
    Assert(Math.Abs(CY - AY) <= 0.001, $"Second ordinary station was not projected onto the corridor spine; y delta={Math.Abs(CY - AY)}.");
    Assert(Math.Abs(DY - AY) > options.LineWidth, "The endpoint branch anchor was unexpectedly flattened into the corridor spine.");
    Assert(BX > AX && CX > BX && DX > CX, "Corridor station order was not preserved after anchor-bounded straightening.");
    Assert(routePoints.Zip(routePoints.Skip(1), (first, second) => IsOctilinearSegment(first, second)).All(value => value), "Anchor-bounded corridor route should render with octilinear legs.");
    AssertValidSvg(xml, "schematic-map anchor-bounded corridor SVG");
}

static void SchematicMapPreservesGenuinelyLongStationGaps()
{
    MetroExportDocument document = CreateSchematicMapLongGapDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1400,
        height: 900,
        legendWidth: 240);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    XElement route = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 9");
    List<(double X, double Y)> routePoints = SplitPoints((string?)route.RouteGeometryPoints()).ToList();

    Assert(routePoints.Count >= 4, "Schematic-map long-gap fixture should render the complete route.");
    IReadOnlyList<double> segmentLengths = routePoints.Zip(routePoints.Skip(1), (a, b) => Distance(a, b)).ToList();
    double ordinaryAverage = (segmentLengths[0] + segmentLengths[2]) / 2.0;
    Assert(segmentLengths[1] > ordinaryAverage * 1.35, $"Genuinely long station gap was flattened too aggressively; long={segmentLengths[1]}, ordinary={ordinaryAverage}.");
    Assert(Math.Abs(segmentLengths[0] - segmentLengths[2]) <= options.GridSize, "Ordinary station gaps should remain visually consistent.");
    AssertValidSvg(xml, "schematic-map long station gap SVG");
}

static void SchematicMapNormalizesNearOctilinearRouteSegments()
{
    MetroExportDocument document = CreateSchematicMapNearOctilinearDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1200,
        height: 800,
        legendWidth: 240);

    SvgRenderResult result = new MetroSvgRenderer().Render(document, options);
    XDocument xml = XDocument.Parse(result.Svg);
    XElement route = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 1");
    List<(double X, double Y)> points = SplitPoints((string?)route.RouteGeometryPoints()).ToList();

    Assert(points.Count >= 3, "Schematic-map octilinear fixture should render at least three route points.");
    for (int i = 1; i < points.Count; i++)
    {
        Assert(IsOctilinearSegment(points[i - 1], points[i]), $"Schematic-map segment {i - 1}->{i} was not horizontal, vertical, or 45-degree diagonal.");
    }

    Assert(result.Warnings.Any(warning => warning.Contains("schematic-map octilinear stations:", StringComparison.Ordinal)), "Schematic-map octilinear diagnostics were not reported.");
    Assert(xml.Descendants().Any(element => (string?)element.Attribute("data-schematic-station-adjustment-reason") == "schematic-map-octilinear-normalization"), "Schematic-map octilinear station adjustment metadata was missing.");
    AssertValidSvg(xml, "schematic-map octilinear normalization SVG");
}

static void SchematicMapStraightensShallowOrdinaryKinks()
{
    MetroExportDocument document = CreateSchematicMapShallowKinkDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1200,
        height: 800,
        legendWidth: 240);
    SetInternalOption(options, "EnableSchematicMapSimpleRunLinearization", false);
    SetInternalOption(options, "EnableSchematicMapOctilinearNormalization", false);
    SetInternalOption(options, "EnableSchematicMapLocalClearance", false);

    SvgRenderResult result = new MetroSvgRenderer().Render(document, options);
    XDocument xml = XDocument.Parse(result.Svg);
    XElement route = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 1");
    List<(double X, double Y)> points = SplitPoints((string?)route.RouteGeometryPoints()).ToList();

    Assert(points.Count == 3, $"Shallow kink fixture should keep its station route chain without synthetic doglegs, found {points.Count} route points.");
    Assert(IsOctilinearSegment(points[0], points[1]), "First shallow-kink leg was not straightened to octilinear.");
    Assert(IsOctilinearSegment(points[1], points[2]), "Second shallow-kink leg was not straightened to octilinear.");
    Assert(Math.Abs(points[0].Y - points[1].Y) <= 0.001 && Math.Abs(points[1].Y - points[2].Y) <= 0.001, "Shallow ordinary kink was not flattened onto the corridor centerline.");
    Assert(result.Warnings.Any(warning => warning.Contains("schematic-map shallow-kink stations:", StringComparison.Ordinal)), "Schematic-map shallow-kink diagnostics were not reported.");
    AssertValidSvg(xml, "schematic-map shallow-kink straightening SVG");
}

static void SchematicMapTreatsSameVisibleLaneBranchStationsAsMovableCorridorNodes()
{
    MetroExportDocument document = CreateSchematicMapSameVisibleLaneBranchDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1400,
        height: 900,
        legendWidth: 240);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    (double AX, double AY) = GetStationCenter(xml, "station_a");
    (double BX, double BY) = GetStationCenter(xml, "station_b");
    (double CX, double CY) = GetStationCenter(xml, "station_c");

    double distanceToCorridor = DistancePointToLine((BX, BY), (AX, AY), (CX, CY));
    Assert(distanceToCorridor <= 0.001, $"Same visible-lane branch station stayed off the shared corridor; distance was {distanceToCorridor:0.###}.");
    AssertValidSvg(xml, "schematic-map same visible-lane branch corridor SVG");
}

static void SchematicMapPreservesOctilinearGrammarAcrossOutputSizes()
{
    MetroExportDocument document = CreateSchematicMapNearOctilinearDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 4200,
        height: 2600,
        legendWidth: 240);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    foreach (XElement route in GetRouteElements(xml))
    {
        List<(double X, double Y)> points = SplitPoints((string?)route.RouteGeometryPoints()).ToList();
        for (int i = 1; i < points.Count; i++)
        {
            Assert(IsOctilinearSegment(points[i - 1], points[i]), $"Schematic-map route {(string?)route.Attribute("data-display-family-key")} segment {i - 1}->{i} lost octilinear grammar after output-size scaling.");
        }
    }

    AssertValidSvg(xml, "schematic-map size-scaled octilinear SVG");
}

static void SchematicMapCollapsesMirroredOutAndBackServiceChains()
{
    MetroExportDocument document = CreateSchematicMapMirroredOutAndBackDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1400,
        height: 900,
        legendWidth: 240);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    XElement route = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 8");
    List<(double X, double Y)> points = SplitPoints((string?)route.RouteGeometryPoints()).ToList();
    (double X, double Y) start = GetStationCenter(xml, "station_a");
    (double X, double Y) turnback = GetStationCenter(xml, "station_d");

    Assert(Distance(points[0], start) < 0.001, "Out-and-back schematic-map route no longer starts at the first service stop.");
    Assert(Distance(points[^1], turnback) < 0.001, "Out-and-back schematic-map route should end at the physical turnback station instead of drawing the mirrored return service.");
    Assert(points.Count < 7, $"Mirrored out-and-back chain was not collapsed before rendering; found {points.Count} route points.");
    AssertValidSvg(xml, "schematic-map mirrored out-and-back SVG");
}

static void SchematicMapSeparatesNonAdjacentRouteStationOverlaps()
{
    MetroExportDocument document = CreateSchematicMapNonAdjacentOverlapDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1400,
        height: 900,
        legendWidth: 240);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    XElement route = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 8");
    List<(double X, double Y)> points = SplitPoints((string?)route.RouteGeometryPoints()).ToList();
    (double X, double Y) first = GetStationCenter(xml, "station_a");
    (double X, double Y) returnArea = GetStationCenter(xml, "station_d");

    Assert(Distance(first, returnArea) > options.LineWidth * 2.2, "Schematic-map left non-adjacent stations visually collapsed onto the same route node.");
    Assert(points.Any(point => Distance(point, first) < 0.001), "Separated route no longer uses the first non-adjacent station center.");
    Assert(points.Any(point => Distance(point, returnArea) < 0.001), "Separated route no longer uses the second non-adjacent station center.");
    AssertValidSvg(xml, "schematic-map non-adjacent overlap SVG");
}

static void SchematicMapInsertsSyntheticBendsForLockedNonOctilinearSegments()
{
    MetroExportDocument document = CreateSchematicMapLockedNonOctilinearSegmentDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1400,
        height: 900,
        legendWidth: 240);
    SetInternalOption(options, "EnableSchematicMapSyntheticBends", true);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    XElement route = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 1");
    List<(double X, double Y)> points = SplitPoints((string?)route.RouteGeometryPoints()).ToList();
    (double X, double Y) start = GetStationCenter(xml, "station_a");
    (double X, double Y) end = GetStationCenter(xml, "station_b");

    Assert((string?)route.Attribute("data-schematic-map-synthetic-bends") == "1", "Schematic-map locked non-octilinear segment did not record its synthetic bend.");
    Assert(points.Count == 3, $"Synthetic bend should insert exactly one intermediate route point, found {points.Count} points.");
    Assert(Distance(points[0], start) < 0.001, "Synthetic bend changed the route start station.");
    Assert(Distance(points[^1], end) < 0.001, "Synthetic bend changed the route end station.");
    Assert(Distance(points[1], start) > options.LineWidth * 4 && Distance(points[1], end) > options.LineWidth * 4, "Synthetic bend was placed too close to a station.");
    Assert(IsOctilinearSegment(points[0], points[1]), "First synthetic-bend route leg was not octilinear.");
    Assert(IsOctilinearSegment(points[1], points[2]), "Second synthetic-bend route leg was not octilinear.");
    AssertValidSvg(xml, "schematic-map synthetic bend SVG");
}

static void SchematicMapSyntheticBendsProtectLongNonOctilinearSegmentsByDefault()
{
    MetroExportDocument document = CreateSchematicMapLockedNonOctilinearSegmentDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1400,
        height: 900,
        legendWidth: 240);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    XElement route = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 1");
    List<(double X, double Y)> points = SplitPoints((string?)route.RouteGeometryPoints()).ToList();

    Assert((string?)route.Attribute("data-schematic-map-synthetic-bends") == "1", "Schematic-map product defaults should protect long locked non-octilinear route segments.");
    Assert(points.Count == 3, $"Default schematic-map route should insert exactly one route grammar bend, found {points.Count} points.");
    Assert(IsOctilinearSegment(points[0], points[1]), "First default route grammar leg was not octilinear.");
    Assert(IsOctilinearSegment(points[1], points[2]), "Second default route grammar leg was not octilinear.");
    AssertValidSvg(xml, "schematic-map default route grammar SVG");
}

static void SchematicMapInsertsCompactBendsForShortNonOctilinearSegments()
{
    MetroExportDocument document = CreateSchematicMapShortNonOctilinearSegmentDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1400,
        height: 900,
        legendWidth: 240);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    XElement route = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 1");
    List<(double X, double Y)> points = SplitPoints((string?)route.RouteGeometryPoints()).ToList();
    (double X, double Y) start = GetStationCenter(xml, "station_a");
    (double X, double Y) end = GetStationCenter(xml, "station_b");

    Assert(Distance(start, end) < options.LineWidth * 10.0, "Short non-octilinear fixture did not render as a compact segment.");
    Assert((string?)route.Attribute("data-schematic-map-synthetic-bends") == "1", "Compact non-octilinear segment should receive a route grammar bend.");
    Assert(points.Count == 3, $"Compact bend should insert exactly one intermediate route point, found {points.Count} points.");
    Assert(Distance(points[0], start) < 0.001, "Compact bend changed the route start station.");
    Assert(Distance(points[^1], end) < 0.001, "Compact bend changed the route end station.");
    Assert(IsOctilinearSegment(points[0], points[1]), "First compact-bend route leg was not octilinear.");
    Assert(IsOctilinearSegment(points[1], points[2]), "Second compact-bend route leg was not octilinear.");
    AssertValidSvg(xml, "schematic-map compact route grammar SVG");
}

static void SchematicMapSyntheticBendsLeaveGeographicUnchanged()
{
    MetroExportDocument document = CreateSchematicMapLockedNonOctilinearSegmentDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.Geographic,
        width: 1400,
        height: 900,
        legendWidth: 240);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    XElement route = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 1");
    List<(double X, double Y)> points = SplitPoints((string?)route.RouteGeometryPoints()).ToList();

    Assert(route.Attribute("data-schematic-map-synthetic-bends") is null, "Geographic output unexpectedly received schematic-map synthetic bend metadata.");
    Assert(points.Count == 2, $"Geographic route should keep the raw two-stop segment, found {points.Count} points.");
    AssertValidSvg(xml, "geographic without schematic-map synthetic bend SVG");
}

static void SchematicMapAddsLocalClearanceNearUnrelatedRouteSegments()
{
    MetroExportDocument document = CreateSchematicMapLocalClearanceDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1200,
        height: 800,
        legendWidth: 240);

    SvgRenderResult result = new MetroSvgRenderer().Render(document, options);
    XDocument xml = XDocument.Parse(result.Svg);

    Assert(result.Warnings.Any(warning => warning.Contains("schematic-map clearance stations:", StringComparison.Ordinal)
        && !warning.Contains("schematic-map clearance stations: 0", StringComparison.Ordinal)), "Schematic-map local clearance did not report any adjusted stations.");
    Assert(xml.Descendants().Any(element => (string?)element.Attribute("data-schematic-station-adjustment-reason") == "schematic-map-local-clearance"), "Schematic-map local clearance station adjustment metadata was missing.");
    Assert(GetRouteElements(xml).Count >= 2, "Schematic-map local clearance fixture should still render both lines.");
    AssertValidSvg(xml, "schematic-map local clearance SVG");
}

static void SchematicMapRendersNonStationRouteCrossingsAsDirectPassThrough()
{
    MetroExportDocument document = CreateSchematicV2CrossingOnlyDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1200,
        height: 800,
        legendWidth: 240);

    SvgRenderResult result = new MetroSvgRenderer().Render(document, options);
    XDocument xml = XDocument.Parse(result.Svg);
    IReadOnlyList<XElement> bridges = GetSchematicMapCrossingBridgeElements(xml);

    Assert(bridges.Count == 0, $"Schematic-map should render non-station crossings directly without extra bridge/gap elements, but found {bridges.Count} crossing elements.");
    Assert(result.Warnings.Any(warning => warning.Contains("Schematic-map crossing audit: non-station crossings: 1; rendered as direct pass-through", StringComparison.Ordinal)), "Schematic-map crossing audit warning was not reported.");
    Assert(GetRouteElements(xml).Count == 2, "Direct crossing rendering should not add extra route polylines.");
    AssertValidSvg(xml, "schematic-map direct crossing SVG");
}

static void SchematicMapDoesNotBridgeStationCrossings()
{
    MetroExportDocument document = CreateSchematicMapStationCrossingDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1200,
        height: 800,
        legendWidth: 240);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);

    Assert(GetSchematicMapCrossingBridgeElements(xml).Count == 0, "Schematic-map should not render a bridge at a shared station/interchange crossing.");
    AssertValidSvg(xml, "schematic-map station crossing SVG");
}

static void LayoutOverrideLoaderBuildsDefaultSidecarPath()
{
    string sidecarPath = LayoutOverrideLoader.GetDefaultSidecarPath(
        @"D:\CS2MetroDiagram\exports\metro-export-TestCity-20260624-123456.json");

    Assert(
        sidecarPath == @"D:\CS2MetroDiagram\exports\metro-export-TestCity-20260624-123456.layout-overrides.json",
        $"Unexpected layout override sidecar path: {sidecarPath}");
}

static void LayoutOverridesMoveStationMarkersAndRoutes()
{
    MetroExportDocument document = CreateSchematicMapCurvedOrdinaryRunDocument();
    SvgRenderOptions baseOptions = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1200,
        height: 800,
        legendWidth: 240);
    XDocument baseXml = XDocument.Parse(new MetroSvgRenderer().Render(document, baseOptions).Svg);
    (double X, double Y) before = GetStationCenter(baseXml, "station_b");

    LayoutOverrideDocument overrides = new()
    {
        Stations =
        {
            ["station_b"] = new StationLayoutOverride { Dx = 42, Dy = -28, Note = "test station nudge" }
        }
    };
    SvgRenderOptions overrideOptions = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1200,
        height: 800,
        legendWidth: 240,
        layoutOverrides: overrides);

    SvgRenderResult result = new MetroSvgRenderer().Render(document, overrideOptions);
    XDocument xml = XDocument.Parse(result.Svg);
    (double X, double Y) after = GetStationCenter(xml, "station_b");
    XElement route = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 3");
    List<(double X, double Y)> routePoints = SplitPoints((string?)route.RouteGeometryPoints()).ToList();
    XElement station = GetStationCircle(xml, "station_b");

    Assert(Math.Abs(after.X - (before.X + 42)) < 0.001, $"Station override did not move x by dx; before={before.X}, after={after.X}.");
    Assert(Math.Abs(after.Y - (before.Y - 28)) < 0.001, $"Station override did not move y by dy; before={before.Y}, after={after.Y}.");
    Assert(routePoints.Any(point => Distance(point, after) < 0.001), "Route polyline did not use the overridden station position.");
    Assert((string?)station.Attribute("data-layout-override") == "station", "Station override debug attribute was missing.");
    Assert((string?)station.Attribute("data-schematic-station-adjustment-reason") == "layout-override", "Station override adjustment reason was missing.");
    Assert(result.Warnings.Any(warning => warning.Contains("Layout overrides: applied station overrides: 1", StringComparison.Ordinal)), "Station override warning was not reported.");
    AssertValidSvg(xml, "layout override moved station route SVG");
}

static void LayoutOverridesMoveStationLabelsIndependently()
{
    MetroExportDocument document = CreateSchematicMapCurvedOrdinaryRunDocument();
    SvgRenderOptions baseOptions = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1200,
        height: 800,
        legendWidth: 240);
    XDocument baseXml = XDocument.Parse(new MetroSvgRenderer().Render(document, baseOptions).Svg);
    XElement baseLabel = GetStationLabel(baseXml, "station_b");
    (double X, double Y) stationBefore = GetStationCenter(baseXml, "station_b");
    double baseX = ReadDouble(baseLabel.Attribute("x"));
    double baseY = ReadDouble(baseLabel.Attribute("y"));

    LayoutOverrideDocument overrides = new()
    {
        Labels =
        {
            ["station_b"] = new LabelLayoutOverride { Dx = -36, Dy = 24, Position = "manual" }
        }
    };
    SvgRenderOptions overrideOptions = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1200,
        height: 800,
        legendWidth: 240,
        layoutOverrides: overrides);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, overrideOptions).Svg);
    XElement label = GetStationLabel(xml, "station_b");
    (double X, double Y) stationAfter = GetStationCenter(xml, "station_b");

    Assert(Math.Abs(stationAfter.X - stationBefore.X) < 0.001 && Math.Abs(stationAfter.Y - stationBefore.Y) < 0.001, "Label-only override unexpectedly moved the station marker.");
    Assert(Math.Abs(ReadDouble(label.Attribute("x")) - (baseX - 36)) < 0.001, "Label override did not move x by dx.");
    Assert(Math.Abs(ReadDouble(label.Attribute("y")) - (baseY + 24)) < 0.001, "Label override did not move y by dy.");
    Assert((string?)label.Attribute("data-layout-override") == "label", "Label override debug attribute was missing.");
    Assert((string?)label.Attribute("data-label-position") == "manual", "Label override did not preserve the manual position name.");
    AssertValidSvg(xml, "layout override moved station label SVG");
}

static void LayoutOverridesHideStationLabels()
{
    MetroExportDocument document = CreateSchematicMapCurvedOrdinaryRunDocument();
    LayoutOverrideDocument overrides = new()
    {
        Labels =
        {
            ["station_b"] = new LabelLayoutOverride { Hidden = true }
        }
    };
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1200,
        height: 800,
        legendWidth: 240,
        layoutOverrides: overrides);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    bool hasLabel = xml
        .Descendants()
        .Any(element => element.Name.LocalName == "text"
            && (string?)element.Attribute("class") == "station-label"
            && (string?)element.Attribute("data-station-id") == "station_b");
    XElement station = GetStationCircle(xml, "station_b");

    Assert(!hasLabel, "Hidden label override should suppress the station label.");
    Assert(station is not null, "Hidden label override should not hide the station marker.");
    AssertValidSvg(xml, "layout override hidden station label SVG");
}

static void LayoutOverridesIgnoreDisabledStationOverrides()
{
    MetroExportDocument document = CreateSchematicMapCurvedOrdinaryRunDocument();
    SvgRenderOptions baseOptions = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1200,
        height: 800,
        legendWidth: 240);
    XDocument baseXml = XDocument.Parse(new MetroSvgRenderer().Render(document, baseOptions).Svg);
    (double X, double Y) before = GetStationCenter(baseXml, "station_b");

    LayoutOverrideDocument overrides = new()
    {
        Stations =
        {
            ["station_b"] = new StationLayoutOverride { Dx = 120, Dy = 80, Enabled = false }
        }
    };
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1200,
        height: 800,
        legendWidth: 240,
        layoutOverrides: overrides);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    (double X, double Y) after = GetStationCenter(xml, "station_b");
    XElement station = GetStationCircle(xml, "station_b");

    Assert(Math.Abs(after.X - before.X) < 0.001 && Math.Abs(after.Y - before.Y) < 0.001, "Disabled station override should not move the station marker.");
    Assert(station.Attribute("data-layout-override") is null, "Disabled station override should not emit an override debug attribute.");
    AssertValidSvg(xml, "layout override disabled station SVG");
}

static void LayoutOverrideIconsRoundTripAndRender()
{
    string tempPath = Path.Combine(Path.GetTempPath(), $"metro-layout-icons-{Guid.NewGuid():N}.json");
    try
    {
        LayoutOverrideDocument overrides = new()
        {
            Icons =
            {
                ["airport-main"] = new MapIconLayoutOverride
                {
                    Type = "airport",
                    X = 320,
                    Y = 180,
                    Size = 40,
                    Label = "Airport"
                },
                ["rail-hub"] = new MapIconLayoutOverride
                {
                    Type = "railway",
                    X = 460,
                    Y = 240,
                    Size = 36
                },
                ["service-notice"] = new MapIconLayoutOverride
                {
                    Type = "information-box",
                    X = 720,
                    Y = 220,
                    Title = "Service notice",
                    Text = "Airport express trains skip Central Park after 22:00.",
                    Width = 320,
                    Height = 150
                }
            }
        };
        LayoutOverrideLoader.SaveToFile(tempPath, overrides);
        LayoutOverrideDocument loaded = LayoutOverrideLoader.LoadFromFile(tempPath);

        Assert(loaded.Icons.Count == 3, "Layout override icon sidecar did not round-trip all map elements.");
        Assert(loaded.Icons["airport-main"].Label == "Airport", "Layout override icon label was not preserved.");
        Assert(loaded.Icons["service-notice"].Title == "Service notice", "Information box title was not preserved.");
        Assert(loaded.Icons["service-notice"].Text?.Contains("Airport express", StringComparison.Ordinal) == true, "Information box text was not preserved.");
        Assert(loaded.Icons["service-notice"].Width == 320 && loaded.Icons["service-notice"].Height == 150, "Information box dimensions were not preserved.");

        SvgRenderOptions options = CreateSchematicOverlapTestOptions(
            SvgLayoutMode.SchematicMap,
            width: 1200,
            height: 800,
            legendWidth: 240,
            layoutOverrides: loaded);
        XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(CreateSchematicMapCurvedOrdinaryRunDocument(), options).Svg);
        List<XElement> icons = xml.Descendants()
            .Where(element => element.Name.LocalName == "g"
                && element.Attribute("data-map-icon-id") is not null)
            .ToList();

        Assert(icons.Count == 3, $"Expected three rendered map elements, found {icons.Count}.");
        XElement airport = icons.Single(element => (string?)element.Attribute("data-map-icon-id") == "airport-main");
        Assert((string?)airport.Attribute("data-map-icon-type") == "airport", "Airport icon type metadata was missing.");
        Assert((string?)airport.Attribute("transform") == "translate(320 180)", "Airport icon did not render at its sidecar coordinates.");
        XElement airportBadge = airport.Descendants().Single(element =>
            (string?)element.Attribute("data-map-icon-visual") == "transport-badge");
        Assert((string?)airportBadge.Attribute("fill") == "#3D9FD3", "Airport icon should use the blue transport badge.");
        Assert(airport.Descendants().Any(element =>
            ((string?)element.Attribute("class"))?.Contains("map-icon-glyph-airport", StringComparison.Ordinal) == true
            && (string?)element.Attribute("fill") == "#ffffff"), "Airport icon should render a white airplane glyph.");
        XElement railway = icons.Single(element => (string?)element.Attribute("data-map-icon-id") == "rail-hub");
        XElement railwayBadge = railway.Descendants().Single(element =>
            (string?)element.Attribute("data-map-icon-visual") == "transport-badge");
        Assert((string?)railwayBadge.Attribute("fill") == "#D9332C", "Railway icon should use the red transport badge.");
        Assert(railway.Descendants().Any(element =>
            ((string?)element.Attribute("class"))?.Contains("map-icon-glyph-railway", StringComparison.Ordinal) == true
            && (string?)element.Attribute("stroke") == "#ffffff"), "Railway icon should render a white railway glyph.");
        Assert(railway.Descendants().Any(element =>
            (string?)element.Attribute("data-map-icon-symbol") == "china-railway-emblem"), "Railway icon should expose the China Railway-style emblem marker.");
        XElement notice = icons.Single(element => (string?)element.Attribute("data-map-icon-id") == "service-notice");
        Assert((string?)notice.Attribute("data-map-icon-type") == "information-box", "Information box type metadata was missing.");
        Assert(notice.Descendants().Any(element =>
            (string?)element.Attribute("class") == "map-information-box-title"
            && element.Value == "Service notice"), "Information box title was not rendered.");
        Assert(notice.Descendants().Any(element =>
            (string?)element.Attribute("class") == "map-information-box-body"
            && element.Value.Contains("Airport express", StringComparison.Ordinal)), "Information box body was not rendered.");
        Assert(icons.All(element => element.Descendants().Any(child =>
            (string?)child.Attribute("class") == "map-icon-hit-target"
            && (string?)child.Attribute("pointer-events") == "all")), "Every map icon should expose an explicit drag hit target.");
        Assert(xml.Descendants().Any(element => element.Name.LocalName == "text"
            && (string?)element.Attribute("class") == "map-icon-label"
            && element.Value == "Airport"), "Map icon label was not rendered.");
        AssertValidSvg(xml, "layout override map icon SVG");
    }
    finally
    {
        if (File.Exists(tempPath))
        {
            File.Delete(tempPath);
        }
    }
}

static void DisabledLayoutOverrideIconsStayHidden()
{
    LayoutOverrideDocument overrides = new()
    {
        Icons =
        {
            ["hidden-icon"] = new MapIconLayoutOverride
            {
                Type = "information",
                X = 200,
                Y = 200,
                Enabled = false
            }
        }
    };
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(
        SvgLayoutMode.SchematicMap,
        width: 1200,
        height: 800,
        legendWidth: 240,
        layoutOverrides: overrides);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(CreateSchematicMapCurvedOrdinaryRunDocument(), options).Svg);

    Assert(!xml.Descendants().Any(element => (string?)element.Attribute("data-map-icon-id") == "hidden-icon"),
        "Disabled map icon should not be rendered.");
    AssertValidSvg(xml, "disabled layout override map icon SVG");
}

static void CanonicalSchematicNetworkSelectsServiceFamilyRoute()
{
    MetroExportDocument document = CreateSchematicV2ServiceVariantSimplificationDocument();

    CanonicalSchematicNetwork network = CanonicalSchematicNetworkBuilder.Build(document);
    CanonicalServiceFamily family = network.Families.Single(family => family.FamilyKey == "Line 10");

    Assert(family.CanonicalLineId == "line_10_local", "Canonical network should choose the all-stop Line 10 local variant.");
    Assert(family.CanonicalStops.SequenceEqual(["station_a", "station_b", "station_c", "station_d", "station_e"]), "Canonical stops should preserve the all-stop service order.");
    Assert(family.HasExpressService, "Canonical network should record that the family has an express service variant.");
    Assert(family.Variants.Single(variant => variant.LineId == "line_10_express").IsExpressService, "Express variant metadata was not detected.");
    Assert(family.Variants.Single(variant => variant.LineId == "line_10_local").IsCanonical, "Local variant should be marked canonical.");
    Assert(network.Stations["station_a"].FamilyKeys.SequenceEqual(["Line 10"]), "Station family membership should collapse variants into one service family.");
}

static void CanonicalSchematicNetworkRecordsExactSharedEdges()
{
    MetroExportDocument document = CreateSchematicV2ExactSharedPlatformDocument();

    CanonicalSchematicNetwork network = CanonicalSchematicNetworkBuilder.Build(document);
    CanonicalCorridorHint sharedEdge = network.CorridorHints.Single(hint =>
        hint.Source == "exact-shared-adjacent-stop-edge"
        && hint.StationIds.SequenceEqual(["station_shared_a", "station_shared_b"]));

    Assert(sharedEdge.FamilyKeys.Count == 2, "Exact shared edge should include both display families.");
    Assert(sharedEdge.Confidence == 1, "Exact shared edge should have full confidence.");
    Assert(network.AdjacencyEdges.Count(edge => edge.EdgeKey == "station_shared_a|station_shared_b") == 2, "Adjacency should preserve one edge per involved family.");
    Assert(network.InterchangeGroups.Any(group => group.StationId == "station_shared_a"), "Shared station should be represented as an interchange/corridor group node.");
}

static void CanonicalSchematicNetworkRecordsGeometryCorridorHints()
{
    MetroExportDocument document = CreateSchematicV2GeometrySharedCorridorDocument();

    CanonicalSchematicNetwork network = CanonicalSchematicNetworkBuilder.Build(document);
    CanonicalCorridorHint geometryHint = network.CorridorHints.Single(hint =>
        hint.Source == "geometry-pathPoints-corridor"
        && hint.FamilyKeys.Contains("Line 2")
        && hint.FamilyKeys.Contains("Line 10"));

    Assert(geometryHint.ApproximateSharedLength >= 300, "Geometry corridor should record a substantial shared pathPoints length.");
    Assert(geometryHint.AverageDistance <= 1, "Synthetic shared pathPoints corridor should have near-zero average distance.");
    Assert(geometryHint.Confidence > 0.35, "Geometry corridor confidence should be strong enough for downstream schematic constraints.");
}

static void SchematicV2ReconstructsFollowerRouteChainWithPassThroughNodes()
{
    MetroExportDocument document = CreateSchematicV2GeometrySharedCorridorDocument();
    MetroLine expressSource = document.Network!.Lines!.Single(line => line.Id == "line_10_express");
    Assert(expressSource.Stops!.SequenceEqual(["station_local_start", "station_corridor_mid", "station_corridor_end", "station_line10_terminal"]), "Fixture express raw stops were unexpectedly changed.");

    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 980, height: 620, legendWidth: 220);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    XElement express = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 10");
    List<(double X, double Y)> points = SplitPoints((string?)express.RouteGeometryPoints()).ToList();

    (double X, double Y) start = GetStationCenter(xml, "station_local_start");
    (double X, double Y) midA = GetStationCenter(xml, "station_corridor_mid");
    (double X, double Y) midB = GetStationCenter(xml, "station_corridor_mid_2");
    (double X, double Y) end = GetStationCenter(xml, "station_corridor_end");
    int startIndex = FindPointIndex(points, start);
    int midAIndex = FindPointIndex(points, midA);
    int midBIndex = FindPointIndex(points, midB);
    int endIndex = FindPointIndex(points, end);

    Assert(points.Count > expressSource.Stops!.Count, "Follower render route chain did not gain pass-through guide nodes.");
    Assert(startIndex >= 0 && midAIndex >= 0 && midBIndex >= 0 && endIndex >= 0, "Follower render route chain does not include the full host corridor interval.");
    Assert(startIndex < midAIndex && midAIndex < midBIndex && midBIndex < endIndex, "Follower render route chain does not preserve host corridor order.");
    Assert(((string?)express.Attribute("data-schematic-v2-route-guide-stations"))?.Contains("station_corridor_mid_2", StringComparison.Ordinal) == true, "Follower route guide debug attributes do not include the second pass-through node.");
    Assert(!expressSource.Stops.Contains("station_corridor_mid_2"), "Pass-through nodes leaked into raw express stops.");
    AssertValidSvg(xml, "schematic-v2 route chain reconstruction SVG");
}

static void SchematicV2MaterializesRouteGuideAsParallelCorridor()
{
    MetroExportDocument document = CreateSchematicV2GeometrySharedCorridorDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 980, height: 620, legendWidth: 220);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    IReadOnlyList<XElement> parallelCorridors = GetSchematicV2ParallelCorridorElements(xml);

    Assert(parallelCorridors.Count == 2, $"Expected two parallel corridor overlays for the materialized shared run, but found {parallelCorridors.Count}.");
    Assert(parallelCorridors.All(element => (string?)element.Attribute("data-schematic-v2-route-guide-materialized") == "true"), "Parallel corridor did not mark route guide materialization.");
    Assert(parallelCorridors.All(element => (string?)element.Attribute("data-schematic-v2-canonical-corridor") == "true"), "Materialized route-guide overlays should be marked as canonical corridor output.");
    Assert(parallelCorridors.All(element => ((string?)element.Attribute("data-schematic-v2-pass-through-stations"))?.Contains("station_corridor_mid", StringComparison.Ordinal) == true), "Parallel corridor did not record the pass-through corridor station.");
    Assert(parallelCorridors.All(element => ((string?)element.Attribute("data-schematic-v2-pass-through-stations"))?.Contains("station_corridor_mid_2", StringComparison.Ordinal) == true), "Parallel corridor did not record the second pass-through corridor station.");
    Assert(parallelCorridors.All(element => int.TryParse((string?)element.Attribute("data-schematic-v2-shared-corridor-point-count"), out int count) && count > 2), "Parallel corridor still looks like a short two-point overlay.");
    Assert(parallelCorridors.Select(element => (string?)element.Attribute("data-display-family-key")).OrderBy(value => value).SequenceEqual(["Line 10", "Line 2"]), "Parallel corridor was not rendered for both display families.");
    AssertValidSvg(xml, "schematic-v2 parallel corridor SVG");
}

static void SchematicV2SharedCorridorIsStableAcrossSizePresets()
{
    MetroExportDocument document = CreateSchematicV2GeometrySharedCorridorDocument();
    XDocument standard = XDocument.Parse(new MetroSvgRenderer().Render(
        document,
        CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 2200, height: 1400, legendWidth: 240)).Svg);
    XDocument poster = XDocument.Parse(new MetroSvgRenderer().Render(
        document,
        CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 3200, height: 2000, legendWidth: 240)).Svg);

    IReadOnlyList<XElement> standardCorridors = GetSchematicV2ParallelCorridorElements(standard)
        .Where(element => (string?)element.Attribute("data-schematic-v2-parallel-corridor-source") == "geometry-route-guide")
        .ToList();
    IReadOnlyList<XElement> posterCorridors = GetSchematicV2ParallelCorridorElements(poster)
        .Where(element => (string?)element.Attribute("data-schematic-v2-parallel-corridor-source") == "geometry-route-guide")
        .ToList();

    Assert(standardCorridors.Count == 2, $"Standard schematic-v2 should preserve the materialized geometry corridor, but found {standardCorridors.Count} overlays.");
    Assert(posterCorridors.Count == 2, $"Poster schematic-v2 should preserve the materialized geometry corridor, but found {posterCorridors.Count} overlays.");
    Assert(
        standardCorridors.Select(element => (string?)element.Attribute("data-display-family-key")).OrderBy(value => value).SequenceEqual(
            posterCorridors.Select(element => (string?)element.Attribute("data-display-family-key")).OrderBy(value => value)),
        "Schematic-v2 materialized different corridor families at different output sizes.");
    Assert(standardCorridors.All(element => (string?)element.Attribute("data-schematic-v2-route-guide-materialized") == "true"), "Standard schematic-v2 did not materialize the route guide.");
    Assert(posterCorridors.All(element => (string?)element.Attribute("data-schematic-v2-route-guide-materialized") == "true"), "Poster schematic-v2 did not materialize the route guide.");
    Assert(standardCorridors.All(element => (string?)element.Attribute("data-schematic-v2-pass-through-stations") == (string?)posterCorridors.First().Attribute("data-schematic-v2-pass-through-stations")), "Standard schematic-v2 did not keep the same pass-through corridor station chain.");
    Assert(standardCorridors.All(element => int.TryParse((string?)element.Attribute("data-schematic-v2-shared-corridor-point-count"), out int count) && count > 2), "Standard schematic-v2 collapsed the corridor into a short overlay.");
    AssertValidSvg(standard, "standard schematic-v2 size-stable corridor SVG");
    AssertValidSvg(poster, "poster schematic-v2 size-stable corridor SVG");
}

static void SchematicV2RendersExpressStripeOnParallelCorridor()
{
    MetroExportDocument document = CreateSchematicV2GeometrySharedCorridorWithExpressFamilyDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 980, height: 620, legendWidth: 220);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);

    IReadOnlyList<XElement> corridorStripes = GetExpressMarkerElements(xml)
        .Where(element => (string?)element.Attribute("data-schematic-v2-parallel-corridor-express-marker") == "true")
        .ToList();

    Assert(corridorStripes.Count == 1, $"Expected one express stripe on the materialized Line 10 shared corridor, but found {corridorStripes.Count}.");
    XElement stripe = corridorStripes.Single();
    Assert((string?)stripe.Attribute("data-display-family-key") == "Line 10", "Parallel corridor express stripe used the wrong family.");
    Assert((string?)stripe.Attribute("data-schematic-v2-shared-corridor-family-b") == "Line 2", "Parallel corridor express stripe did not keep shared corridor metadata.");
    Assert(int.TryParse((string?)stripe.Attribute("data-schematic-v2-shared-corridor-point-count"), out int count) && count > 2, "Parallel corridor express stripe was not drawn across the materialized corridor run.");
    Assert(ReadStrokeWidth(stripe) < 8.68, "Parallel corridor express stripe should remain an internal white marker.");
    AssertValidSvg(xml, "schematic-v2 parallel corridor express stripe SVG");
}

static void SchematicV2NormalizesCanonicalBacktrackingRouteChains()
{
    MetroExportDocument document = CreateSchematicV2BacktrackingCanonicalRouteDocument();
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(
        document,
        CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 980, height: 620, legendWidth: 220)).Svg);

    XElement route = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 10");
    List<(double X, double Y)> points = SplitPoints((string?)route.RouteGeometryPoints()).ToList();

    Assert((string?)route.Attribute("data-line-id") == "line_10_local", "Backtracking fixture did not select the canonical local route.");
    Assert(points.Count == 4, $"Backtracking canonical route should be normalized to one visible direction, but rendered {points.Count} points.");
    Assert(points.Any(point => Distance(point, GetStationCenter(xml, "station_d")) < 0.001), "Normalized route lost the far terminal.");
    Assert(FindPointIndex(points, GetStationCenter(xml, "station_d")) == points.Count - 1, "Normalized route still contains points after the far terminal.");
    AssertValidSvg(xml, "schematic-v2 normalized backtracking route SVG");
}

static void SchematicV2StraightensZigzagTerminalTails()
{
    MetroExportDocument document = CreateSchematicV2ZigzagTerminalTailDocument();
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(
        document,
        CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 1600, height: 1000, legendWidth: 220)).Svg);

    XElement route = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Tail Line");
    List<(double X, double Y)> points = SplitPoints((string?)route.RouteGeometryPoints()).ToList();

    (double X, double Y) anchor = GetStationCenter(xml, "station_anchor");
    (double X, double Y) terminal = GetStationCenter(xml, "station_terminal");
    (double X, double Y) bendA = GetStationCenter(xml, "station_bend_a");
    (double X, double Y) bendB = GetStationCenter(xml, "station_bend_b");

    Assert(points.Count == 4, $"Terminal tail fixture should render four route points, but rendered {points.Count}.");
    Assert(DistancePointToLine(bendA, anchor, terminal) < 0.001, "First terminal-tail bend was not straightened onto the anchor-terminal line.");
    Assert(DistancePointToLine(bendB, anchor, terminal) < 0.001, "Second terminal-tail bend was not straightened onto the anchor-terminal line.");
    Assert(FindPointIndex(points, anchor) == 0, "Terminal tail straightening moved the anchor out of route order.");
    Assert(FindPointIndex(points, terminal) == points.Count - 1, "Terminal tail straightening moved the terminal out of route order.");
    AssertValidSvg(xml, "schematic-v2 straightened terminal tail SVG");
}

static void SchematicV2DoesNotMistakeSingleCrossingsForSharedCorridors()
{
    MetroExportDocument document = CreateSchematicV2CrossingOnlyDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 980, height: 620, legendWidth: 220);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);

    XElement vertical = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-display-family-key") == "Line 10");
    List<(double X, double Y)> points = SplitPoints((string?)vertical.RouteGeometryPoints()).ToList();

    Assert(points.Count == 2, "Single-point crossing was incorrectly expanded into a shared corridor guide.");
}

static void SchematicV2DoesNotRenderParallelCorridorForSingleCrossing()
{
    MetroExportDocument document = CreateSchematicV2CrossingOnlyDocument();
    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, width: 980, height: 620, legendWidth: 220);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);

    Assert(GetSchematicV2ParallelCorridorElements(xml).Count == 0, "Single-point crossing incorrectly rendered a schematic-v2 parallel corridor.");
}

static void SchematicV2DoesNotMergeNonSharedLines()
{
    MetroExportDocument document = CreateSchematicOverlapDocument(
        new SchematicLineSpec("line_2", "2号线", ["station_a", "station_b"]),
        new SchematicLineSpec("line_10", "10号线", ["station_b", "station_c"]));

    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicMap, minStationSpacing: 64);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    IReadOnlyList<XElement> routes = GetRouteElements(xml);

    Assert(routes.Count == 2, "Non-shared schematic-v2 lines should remain separate display routes.");
    Assert(!ContainsAdjacentSegment(
        SplitPoints((string?)routes.Single(route => (string?)route.Attribute("data-display-family-key") == "2号线").RouteGeometryPoints()).ToList(),
        GetStationCenter(xml, "station_b"),
        GetStationCenter(xml, "station_c")),
        "2号线 was incorrectly merged onto the 10号线-only edge.");
}

static void SchematicV2LeavesGeographicUnaffected()
{
    MetroExportDocument document = CreateSchematicOverlapDocument(
        new SchematicLineSpec("line_2", "Line 2", ["station_a", "station_b"]));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateSchematicOverlapTestOptions(SvgLayoutMode.Geographic)).Svg);
    XElement routes = xml.Descendants().First(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "routes");
    Assert((string?)routes.Attribute("data-layout") == "geographic", "Geographic layout was affected by schematic-v2.");
    Assert(GetRouteElements(xml).All(route => route.Attribute("data-schematic-station-adjusted") is null), "Geographic routes should not include schematic-v2 station adjustment attributes.");
}

static void IntercityGeometryClipsOutsideTailsWithoutChangingCityBounds()
{
    IntercityGeometryFixture fixture = LoadIntercityGeometryFixture("sample-intercity-outside-tail.json");
    IntercityGeographicGeometryOptions options = new()
    {
        EnvelopeMarginRatio = 0,
        MinimumMargin = 100
    };

    IntercityClippedGeometry geometry = IntercityGeographicGeometry.ClipToCityEnvelope(
        fixture.RoutePoints,
        fixture.CityAnchors,
        options);

    AssertAlmostEqual(geometry.Envelope.MinX, -100, "City envelope min X should be derived from station anchors.");
    AssertAlmostEqual(geometry.Envelope.MaxX, 1100, "City envelope max X should ignore the outside route tail.");
    AssertAlmostEqual(geometry.Envelope.MinZ, -100, "City envelope min Z should be derived from station anchors.");
    AssertAlmostEqual(geometry.Envelope.MaxZ, 900, "City envelope max Z should ignore the outside route tail.");
    Assert(geometry.ClippedSegmentCount == 1, "Expected the outside tail transition segment to be clipped exactly once.");
}

static void IntercityGeometryPreservesRouteOrderAndEmitsContinuation()
{
    IntercityGeometryFixture fixture = LoadIntercityGeometryFixture("sample-intercity-outside-tail.json");
    IntercityClippedGeometry geometry = IntercityGeographicGeometry.ClipToCityEnvelope(
        fixture.RoutePoints,
        fixture.CityAnchors,
        new IntercityGeographicGeometryOptions
        {
            EnvelopeMarginRatio = 0,
            MinimumMargin = 100
        });

    Assert(geometry.Polylines.Count == fixture.Expected.PolylineCount, "Outside-tail fixture produced an unexpected polyline count.");
    Assert(geometry.Continuations.Count == fixture.Expected.ContinuationCount, "Outside-tail fixture produced an unexpected continuation count.");

    IReadOnlyList<GeographicPoint> route = geometry.Polylines.Single();
    Assert(route.Count >= 4, "Clipped route should preserve all in-city points plus its boundary intersection.");
    Assert(route[0] == fixture.RoutePoints[0], "Clipped route did not preserve its first in-city point.");
    Assert(route[1] == fixture.RoutePoints[1], "Clipped route changed in-city point order.");
    Assert(route[2] == fixture.RoutePoints[2], "Clipped route changed the last in-city source point.");
    Assert(geometry.Envelope.Contains(route[^1], 0.0001), "Clipped route endpoint should lie on the city envelope.");

    IntercityContinuationMarker continuation = geometry.Continuations.Single();
    Assert(continuation.OutwardDirection.X > 0 && continuation.OutwardDirection.Z > 0, "Continuation arrow should point toward the removed outside tail.");
}

static void IntercityGeometryHandlesRoutesThroughBothCityBoundaries()
{
    IntercityGeometryFixture fixture = LoadIntercityGeometryFixture("sample-intercity-through-route.json");
    IntercityClippedGeometry geometry = IntercityGeographicGeometry.ClipToCityEnvelope(
        fixture.RoutePoints,
        fixture.CityAnchors,
        new IntercityGeographicGeometryOptions
        {
            EnvelopeMarginRatio = 0,
            MinimumMargin = 80
        });

    Assert(geometry.Polylines.Count == fixture.Expected.PolylineCount, "Through-route fixture should remain one continuous in-city polyline.");
    Assert(geometry.Continuations.Count == fixture.Expected.ContinuationCount, "Through-route fixture should have one continuation at each boundary.");
    Assert(geometry.ClippedSegmentCount == 2, "Through-route fixture should clip one entering and one exiting segment.");
    Assert(geometry.Polylines.Single().Any(point => point == new GeographicPoint(0, 0)), "Through-route fixture lost its central route point.");
}

static void IntercityProjectionUsesOneUniformScale()
{
    GeographicPoint[] anchors =
    [
        new GeographicPoint(0, 0),
        new GeographicPoint(1000, 0),
        new GeographicPoint(1000, 500),
        new GeographicPoint(0, 500)
    ];
    GeographicPoint[] route =
    [
        new GeographicPoint(0, 0),
        new GeographicPoint(1000, 0),
        new GeographicPoint(1000, 500)
    ];
    IntercityClippedGeometry geometry = IntercityGeographicGeometry.ClipToCityEnvelope(
        route,
        anchors,
        new IntercityGeographicGeometryOptions
        {
            EnvelopeMarginRatio = 0,
            MinimumMargin = 0
        });
    IntercityProjectedGeometry projected = IntercityGeographicGeometry.Project(
        geometry,
        new IntercityCanvasViewport(1200, 800, 100, 100, 100, 100));

    IReadOnlyList<IntercityCanvasPoint> points = projected.Polylines.Single();
    double projectedHorizontal = CanvasDistance(points[0], points[1]);
    double projectedVertical = CanvasDistance(points[1], points[2]);
    AssertAlmostEqual(projectedHorizontal / projectedVertical, 2, "Projection should use one uniform scale for both axes.");
    AssertAlmostEqual(projected.Scale, 1, "Expected the 1000-unit route to fit the 1000-pixel drawable width.");
}

static void IntercityOutsideTailsDoNotChangeProjectedCityGeometry()
{
    GeographicPoint[] anchors =
    [
        new GeographicPoint(0, 0),
        new GeographicPoint(1000, 0),
        new GeographicPoint(1000, 800),
        new GeographicPoint(0, 800)
    ];
    GeographicPoint[] cityRoute =
    [
        new GeographicPoint(100, 100),
        new GeographicPoint(500, 400),
        new GeographicPoint(900, 700)
    ];
    GeographicPoint[] routeWithTail =
    [
        .. cityRoute,
        new GeographicPoint(50000, 40000)
    ];
    IntercityGeographicGeometryOptions options = new()
    {
        EnvelopeMarginRatio = 0,
        MinimumMargin = 100
    };
    IntercityCanvasViewport viewport = new(1600, 1000, 80, 80, 80, 80);

    IntercityProjectedGeometry withoutTail = IntercityGeographicGeometry.Project(
        IntercityGeographicGeometry.ClipToCityEnvelope(cityRoute, anchors, options),
        viewport);
    IntercityProjectedGeometry withTail = IntercityGeographicGeometry.Project(
        IntercityGeographicGeometry.ClipToCityEnvelope(routeWithTail, anchors, options),
        viewport);

    IReadOnlyList<IntercityCanvasPoint> expected = withoutTail.Polylines.Single();
    IReadOnlyList<IntercityCanvasPoint> actual = withTail.Polylines.Single();
    for (int i = 0; i < expected.Count; i++)
    {
        AssertAlmostEqual(actual[i].X, expected[i].X, "Outside tail changed an in-city projected X coordinate.");
        AssertAlmostEqual(actual[i].Y, expected[i].Y, "Outside tail changed an in-city projected Y coordinate.");
    }
}

static void IntercityRailPatternEmitsEqualExplicitMarks()
{
    IntercityRailPatternOptions options = new()
    {
        MarkLength = 8,
        GapLength = 12,
        MarkWidth = 4
    };
    IReadOnlyList<IntercityRailMark> marks = IntercityRailPattern.BuildInlineMarks(
        [
            new IntercityCanvasPoint(0, 0),
            new IntercityCanvasPoint(120, 0)
        ],
        options);

    Assert(marks.Count == 6, $"Expected 6 centered railway marks, found {marks.Count}.");
    for (int i = 0; i < marks.Count; i++)
    {
        AssertAlmostEqual(
            CanvasDistance(marks[i].Start, marks[i].End),
            options.MarkLength,
            "An explicit railway mark did not preserve the configured length.");
        if (i > 0)
        {
            AssertAlmostEqual(
                marks[i].Start.X - marks[i - 1].End.X,
                options.GapLength,
                "Explicit railway marks did not preserve the configured gap.");
        }
    }

    AssertAlmostEqual(marks[0].Start.X, 6, "Railway marks were not centered at the start of the route.");
    AssertAlmostEqual(120 - marks[^1].End.X, 6, "Railway marks were not centered at the end of the route.");
}

static void IntercityRailwayStaysVisuallySubordinateToMetroRoutes()
{
    double desktopMetroWidth = 9;
    double portableMetroWidth = 7;
    double desktopRailWidth = IntercityRailPatternOptions.ResolveRouteBaseWidth(desktopMetroWidth);
    double portableRailWidth = IntercityRailPatternOptions.ResolveRouteBaseWidth(portableMetroWidth);

    Assert(desktopRailWidth < desktopMetroWidth,
        "Desktop intercity railway should be thinner than the metro route.");
    Assert(portableRailWidth < portableMetroWidth,
        "Portable intercity railway should be thinner than the metro route.");
    AssertAlmostEqual(desktopRailWidth, 6.48,
        "Desktop intercity route width ratio changed unexpectedly.");
    AssertAlmostEqual(portableRailWidth, 5.5,
        "Portable intercity minimum route width changed unexpectedly.");

    IntercityRailPatternOptions pattern = IntercityRailPatternOptions.FromBaseWidth(desktopRailWidth);
    Assert(pattern.MarkWidth < desktopRailWidth * 0.4,
        "White railway inserts became visually dominant after route thinning.");
}

static void PassengerRailClassifierAcceptsTrainLinePrefabEvidence()
{
    PassengerRailClassification classification = PassengerIntercityRailClassifier.Classify(
        new PassengerRailEvidence
        {
            LinePrefabIsTrain = true
        });

    Assert(classification.Included, "TransportLineData Train evidence should include a passenger intercity candidate.");
    Assert(classification.Evidence.Contains("line-prefab:train"), "Train line-prefab evidence was not retained for diagnostics.");
}

static void PassengerRailClassifierAcceptsPassengerVehicleEvidence()
{
    PassengerRailClassification classification = PassengerIntercityRailClassifier.Classify(
        new PassengerRailEvidence
        {
            VehiclePrefabIsTrain = true
        });

    Assert(classification.Included, "Passenger train vehicle evidence should include an intercity candidate.");
    Assert(classification.Evidence.Contains("vehicle-prefab:passenger-train"), "Passenger vehicle evidence was not retained for diagnostics.");
}

static void PassengerRailClassifierAcceptsTrainStopFallbackEvidence()
{
    PassengerRailClassification classification = PassengerIntercityRailClassifier.Classify(
        new PassengerRailEvidence
        {
            WaypointHasTrainStop = true,
            TrainStopCount = 3,
            OutsideConnectionReferenceCount = 1
        });

    Assert(classification.Included, "A TrainStop waypoint should recover a passenger candidate when prefab evidence is unavailable.");
    Assert(classification.Evidence.Contains("train-stop-count:3"), "TrainStop count was not retained for diagnostics.");
    Assert(classification.Evidence.Contains("outside-connection-references:1"), "Outside-connection evidence was not retained for diagnostics.");
}

static void PassengerRailClassifierGivesCargoEvidenceExclusionPriority()
{
    PassengerRailClassification classification = PassengerIntercityRailClassifier.Classify(
        new PassengerRailEvidence
        {
            LinePrefabIsTrain = true,
            VehiclePrefabIsTrain = true,
            WaypointHasTrainStop = true,
            VehiclePrefabIsCargo = true
        });

    Assert(!classification.Included, "Explicit cargo vehicle evidence must override generic Train transport evidence.");
    Assert(classification.Reason == "excluded-cargo-or-freight", "Cargo exclusion did not report its stable diagnostic reason.");
}

static void PassengerIntercityCollectorRemainsHiddenAndDefaultOff()
{
    string root = FindRepositoryRoot();
    string setting = File.ReadAllText(Path.Combine(root, "CS2 Metro", "Setting.cs"));
    string exporter = File.ReadAllText(Path.Combine(root, "CS2 Metro", "RealMetroJsonExporter.cs"));
    string collector = File.ReadAllText(Path.Combine(root, "CS2 Metro", "PassengerIntercityRailCollector.cs"));

    Assert(setting.Contains("[SettingsUIHidden]", StringComparison.Ordinal)
        && setting.Contains("ExportPassengerIntercityRailDevelopment", StringComparison.Ordinal),
        "Passenger intercity development setting is no longer hidden.");
    Assert(setting.Contains("ExportPassengerIntercityRailDevelopment = false;", StringComparison.Ordinal),
        "Passenger intercity development setting no longer resets to false.");
    Assert(exporter.Contains("&& Mod.Settings.ExportPassengerIntercityRailDevelopment", StringComparison.Ordinal),
        "Exporter no longer gates passenger intercity collection behind the hidden development setting.");
    Assert(collector.Contains("CargoTransportVehicleData", StringComparison.Ordinal)
        && collector.Contains("CargoTransportStationData", StringComparison.Ordinal),
        "Passenger collector lost explicit cargo vehicle/station exclusion checks.");
}

static void IntercityRenderersKeepRailHiddenAndGeographicOnly()
{
    MetroExportDocument document = CreateIntercityRendererDocument();
    MetroNetworkSnapshot snapshot = MetroNetworkSnapshotAdapter.FromDocument(document);

    XDocument desktopDefault = XDocument.Parse(new MetroSvgRenderer().Render(
        document,
        new SvgRenderOptions
        {
            LayoutMode = SvgLayoutMode.Geographic,
            UsePathPoints = true
        }).Svg);
    Assert(!desktopDefault.Descendants().Any(element =>
        ((string?)element.Attribute("class") ?? string.Empty).Contains("intercity-rail", StringComparison.Ordinal)),
        "Desktop renderer exposed passenger rail while the development option was disabled.");

    XDocument desktopSchematic = XDocument.Parse(new MetroSvgRenderer().Render(
        document,
        new SvgRenderOptions
        {
            LayoutMode = SvgLayoutMode.SchematicMap,
            EnableIntercityRail = true
        }).Svg);
    Assert(!desktopSchematic.Descendants().Any(element =>
        (string?)element.Attribute("data-line-id") == "train_1"),
        "Desktop schematic mode rendered the development intercity route.");

    XDocument portableDefault = XDocument.Parse(new PortableMetroSvgRenderer().Render(
        snapshot,
        new PortableRenderOptions
        {
            LayoutMode = PortableLayoutMode.Geographic
        }).Svg);
    Assert(!portableDefault.Descendants().Any(element =>
        ((string?)element.Attribute("class") ?? string.Empty).Contains("intercity-rail", StringComparison.Ordinal)),
        "Portable renderer exposed passenger rail while the development option was disabled.");

    XDocument portableSchematic = XDocument.Parse(new PortableMetroSvgRenderer().Render(
        snapshot,
        new PortableRenderOptions
        {
            LayoutMode = PortableLayoutMode.SchematicAnneal,
            ShowIntercityRail = true
        }).Svg);
    Assert(!portableSchematic.Descendants().Any(element =>
        (string?)element.Attribute("data-line-id") == "train_1"),
        "Portable schematic mode rendered the development intercity route.");
}

static void DesktopGeographicRendersClippedPassengerRailwayStyle()
{
    MetroExportDocument document = CreateIntercityRendererDocument();
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(
        document,
        new SvgRenderOptions
        {
            LayoutMode = SvgLayoutMode.Geographic,
            UsePathPoints = true,
            EnableIntercityRail = true,
            EnableServiceFamilyMerge = false,
            Width = 1600,
            Height = 1000,
            LegendWidth = 220
        }).Svg);

    Assert(xml.Descendants().Any(element =>
        ((string?)element.Attribute("class") ?? string.Empty).Contains("intercity-rail-base", StringComparison.Ordinal)
        && (string?)element.Attribute("data-line-id") == "train_1"),
        "Desktop geographic renderer did not emit the passenger railway base stroke.");
    Assert(xml.Descendants().Any(element =>
        ((string?)element.Attribute("class") ?? string.Empty).Contains("intercity-rail-sleepers", StringComparison.Ordinal)
        && (string?)element.Attribute("data-line-id") == "train_1"),
        "Desktop geographic renderer did not emit the equal-spaced white railway marks.");
    Assert(!xml.Descendants().Any(element =>
        ((string?)element.Attribute("class") ?? string.Empty).Contains("intercity-continuation", StringComparison.Ordinal)
        && (string?)element.Attribute("data-line-id") == "train_1"),
        "Desktop geographic renderer should use a clean clipped endpoint without an arrow.");
    Assert(xml.Descendants().Any(element => (string?)element.Attribute("data-station-id") == "train_inside"),
        "Desktop geographic renderer lost the in-city passenger station.");
    Assert(!xml.Descendants().Any(element => (string?)element.Attribute("data-station-id") == "train_outside"),
        "Desktop geographic renderer drew an outside-city passenger station.");
    Assert(xml.Descendants().Any(element => (string?)element.Attribute("data-legend-mode") == "train"),
        "Desktop legend did not explain the passenger railway symbol.");
    AssertValidSvg(xml, "desktop intercity geographic SVG");
}

static void PortableGeographicMatchesPassengerRailwayClippingSemantics()
{
    MetroNetworkSnapshot snapshot = MetroNetworkSnapshotAdapter.FromDocument(CreateIntercityRendererDocument());
    XDocument xml = XDocument.Parse(new PortableMetroSvgRenderer().Render(
        snapshot,
        new PortableRenderOptions
        {
            LayoutMode = PortableLayoutMode.Geographic,
            ShowIntercityRail = true,
            Width = 1600,
            Height = 1000,
            LegendWidth = 220
        }).Svg);

    Assert(xml.Descendants().Any(element =>
        ((string?)element.Attribute("class") ?? string.Empty).Contains("intercity-rail-base", StringComparison.Ordinal)
        && (string?)element.Attribute("data-line-id") == "train_1"),
        "Portable geographic renderer did not emit the passenger railway base stroke.");
    Assert(xml.Descendants().Any(element =>
        ((string?)element.Attribute("class") ?? string.Empty).Contains("intercity-rail-sleepers", StringComparison.Ordinal)
        && (string?)element.Attribute("data-line-id") == "train_1"),
        "Portable geographic renderer did not emit equal-spaced white railway marks.");
    Assert(!xml.Descendants().Any(element =>
        ((string?)element.Attribute("class") ?? string.Empty).Contains("intercity-continuation", StringComparison.Ordinal)
        && (string?)element.Attribute("data-line-id") == "train_1"),
        "Portable geographic renderer should use a clean clipped endpoint without an arrow.");
    Assert(xml.Descendants().Any(element => (string?)element.Attribute("data-station-id") == "train_inside"),
        "Portable geographic renderer lost the in-city passenger station.");
    Assert(!xml.Descendants().Any(element => (string?)element.Attribute("data-station-id") == "train_outside"),
        "Portable geographic renderer drew an outside-city passenger station.");
    AssertValidSvg(xml, "portable intercity geographic SVG");
}

static void IntercityRenderersShareExplicitRailPatternTokens()
{
    MetroExportDocument document = CreateIntercityRendererDocument();
    XDocument desktop = XDocument.Parse(new MetroSvgRenderer().Render(
        document,
        new SvgRenderOptions
        {
            LayoutMode = SvgLayoutMode.Geographic,
            UsePathPoints = true,
            EnableIntercityRail = true,
            EnableServiceFamilyMerge = false,
            Width = 1600,
            Height = 1000,
            LegendWidth = 220,
            LineWidth = 12
        }).Svg);
    XDocument portable = XDocument.Parse(new PortableMetroSvgRenderer().Render(
        MetroNetworkSnapshotAdapter.FromDocument(document),
        new PortableRenderOptions
        {
            LayoutMode = PortableLayoutMode.Geographic,
            ShowIntercityRail = true,
            Width = 1600,
            Height = 1000,
            LegendWidth = 220,
            RouteWidth = 12
        }).Svg);

    XElement desktopMarks = desktop.Descendants().First(element =>
        ((string?)element.Attribute("class") ?? string.Empty).Contains("intercity-rail-sleepers", StringComparison.Ordinal));
    XElement desktopBase = desktop.Descendants().First(element =>
        ((string?)element.Attribute("class") ?? string.Empty).Contains("intercity-rail-base", StringComparison.Ordinal));
    XElement portableMarks = portable.Descendants().First(element =>
        ((string?)element.Attribute("class") ?? string.Empty).Contains("intercity-rail-sleepers", StringComparison.Ordinal));

    Assert(desktopMarks.Name.LocalName == "path" && portableMarks.Name.LocalName == "path",
        "Intercity renderers should emit explicit mark paths instead of browser-dependent dashed polylines.");
    Assert(desktopMarks.Attribute("stroke-dasharray") is null
        && portableMarks.Attribute("stroke-dasharray") is null,
        "Intercity rail marks still depend on stroke-dasharray.");
    Assert((string?)desktopMarks.Attribute("data-intercity-pattern") == "explicit-equal-spacing"
        && (string?)portableMarks.Attribute("data-intercity-pattern") == "explicit-equal-spacing",
        "Intercity renderers did not identify the explicit equal-spacing pattern.");
    Assert((string?)desktopMarks.Attribute("data-intercity-mark-length")
        == (string?)portableMarks.Attribute("data-intercity-mark-length"),
        "Desktop and portable renderers use different railway mark lengths.");
    Assert((string?)desktopMarks.Attribute("data-intercity-mark-gap")
        == (string?)portableMarks.Attribute("data-intercity-mark-gap"),
        "Desktop and portable renderers use different railway mark gaps.");
    Assert(int.Parse((string?)desktopMarks.Attribute("data-intercity-mark-count") ?? "0", CultureInfo.InvariantCulture) > 0,
        "Desktop railway pattern did not emit any explicit marks.");
    Assert(int.Parse((string?)portableMarks.Attribute("data-intercity-mark-count") ?? "0", CultureInfo.InvariantCulture) > 0,
        "Portable railway pattern did not emit any explicit marks.");
    string[] desktopBaseClasses = ((string?)desktopBase.Attribute("class") ?? string.Empty)
        .Split(' ', StringSplitOptions.RemoveEmptyEntries);
    string[] desktopMarkClasses = ((string?)desktopMarks.Attribute("class") ?? string.Empty)
        .Split(' ', StringSplitOptions.RemoveEmptyEntries);
    Assert(!desktopBaseClasses.Contains("route", StringComparer.Ordinal)
        && !desktopMarkClasses.Contains("route", StringComparer.Ordinal),
        "Desktop intercity rail layers must not inherit the generic route CSS width.");
}

static void IntercityLegendsUseParallelTransportModeGroups()
{
    MetroExportDocument document = CreateIntercityRendererDocument();
    XDocument desktop = XDocument.Parse(new MetroSvgRenderer().Render(
        document,
        new SvgRenderOptions
        {
            LayoutMode = SvgLayoutMode.Geographic,
            UsePathPoints = true,
            EnableIntercityRail = true,
            EnableServiceFamilyMerge = false,
            Width = 1600,
            Height = 1000,
            LegendWidth = 220
        }).Svg);
    XDocument portable = XDocument.Parse(new PortableMetroSvgRenderer().Render(
        MetroNetworkSnapshotAdapter.FromDocument(document),
        new PortableRenderOptions
        {
            LayoutMode = PortableLayoutMode.Geographic,
            ShowIntercityRail = true,
            Width = 1600,
            Height = 1000,
            LegendWidth = 220,
            LegendHeader = "线路"
        }).Svg);
    XDocument transitMap = XDocument.Parse(new MetroSvgRenderer().Render(
        document,
        new SvgRenderOptions
        {
            LayoutMode = SvgLayoutMode.Geographic,
            MapStyle = SvgMapStyle.TransitMap,
            UsePathPoints = true,
            EnableIntercityRail = true,
            EnableServiceFamilyMerge = false,
            Width = 2200,
            Height = 1400,
            LegendWidth = 240
        }).Svg);

    AssertParallelTransportModeLegend(desktop, "desktop");
    AssertParallelTransportModeLegend(portable, "portable");
    AssertParallelTransportModeLegend(transitMap, "transit-map");
    AssertValidSvg(desktop, "desktop parallel transport-mode legend SVG");
    AssertValidSvg(portable, "portable parallel transport-mode legend SVG");
    AssertValidSvg(transitMap, "transit-map parallel transport-mode legend SVG");

    static void AssertParallelTransportModeLegend(XDocument svg, string rendererName)
    {
        XElement legend = svg.Descendants().First(element =>
            (string?)element.Attribute("data-legend-layout") == "parallel-mode-groups");
        XElement metroGroup = legend.Descendants().First(element =>
            (string?)element.Attribute("data-legend-group") == "metro");
        XElement intercityGroup = legend.Descendants().First(element =>
            (string?)element.Attribute("data-legend-group") == "intercity");
        XElement metroTitle = metroGroup.Descendants().First(element =>
            (string?)element.Attribute("data-legend-group-title") == "metro");
        XElement intercityTitle = intercityGroup.Descendants().First(element =>
            (string?)element.Attribute("data-legend-group-title") == "intercity");

        double metroX = double.Parse((string?)metroTitle.Attribute("x") ?? "0", CultureInfo.InvariantCulture);
        double intercityX = double.Parse((string?)intercityTitle.Attribute("x") ?? "0", CultureInfo.InvariantCulture);
        Assert(intercityX > metroX,
            $"{rendererName} intercity legend group was not placed beside the metro group.");
        Assert(!metroGroup.Descendants().Any(element => (string?)element.Attribute("data-legend-mode") == "train"),
            $"{rendererName} metro legend group still contains a passenger-rail sample.");
        Assert(intercityGroup.Descendants().Any(element => (string?)element.Attribute("data-legend-mode") == "train"),
            $"{rendererName} intercity legend group did not contain the passenger-rail sample.");
    }
}

static void IntercityRenderersOmitOutsideCityContinuationArrows()
{
    MetroExportDocument document = CreateIntercityRendererDocument();
    MetroNetwork network = document.Network!;
    List<MetroLine> lines = network.Lines!;
    MetroLine train = lines.Single(line => line.Id == "train_1");
    lines.Add(new MetroLine
    {
        Id = "train_2",
        Name = "Intercity Railway Express",
        Color = train.Color,
        Mode = train.Mode,
        Stops = train.Stops!.ToList(),
        PathPoints = train.PathPoints!.Select(point => new MetroPathPoint
        {
            X = point.X,
            Z = point.Z,
            Source = point.Source,
            SegmentEntity = point.SegmentEntity
        }).ToList()
    });

    SvgRenderOptions desktopOptions = new()
    {
        LayoutMode = SvgLayoutMode.Geographic,
        UsePathPoints = true,
        EnableIntercityRail = true,
        EnableServiceFamilyMerge = false,
        Width = 1600,
        Height = 1000,
        LegendWidth = 220
    };
    XDocument desktop = XDocument.Parse(new MetroSvgRenderer().Render(document, desktopOptions).Svg);

    MetroNetworkSnapshot snapshot = MetroNetworkSnapshotAdapter.FromDocument(document);
    PortableRenderOptions portableOptions = new()
    {
        LayoutMode = PortableLayoutMode.Geographic,
        ShowIntercityRail = true,
        Width = 1600,
        Height = 1000,
        LegendWidth = 220
    };
    XDocument portable = XDocument.Parse(new PortableMetroSvgRenderer().Render(snapshot, portableOptions).Svg);

    int desktopContinuations = desktop.Descendants().Count(element =>
        ((string?)element.Attribute("class") ?? string.Empty).Contains("intercity-continuation", StringComparison.Ordinal));
    int portableContinuations = portable.Descendants().Count(element =>
        ((string?)element.Attribute("class") ?? string.Empty).Contains("intercity-continuation", StringComparison.Ordinal));

    Assert(desktopContinuations == 0,
        $"Desktop renderer emitted {desktopContinuations} continuation arrows after the arrow-free style change.");
    Assert(portableContinuations == 0,
        $"Portable renderer emitted {portableContinuations} continuation arrows after the arrow-free style change.");
}

static MetroExportDocument CreateIntercityRendererDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Passenger Rail Test City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "metro_a",
                    Name = "Metro A",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["metro_1"]
                },
                new MetroStation
                {
                    Id = "metro_b",
                    Name = "Metro B",
                    Position = new MetroPosition { X = 1000, Z = 0 },
                    Lines = ["metro_1"]
                },
                new MetroStation
                {
                    Id = "metro_c",
                    Name = "Metro C",
                    Position = new MetroPosition { X = 1000, Z = 800 },
                    Lines = ["metro_1"]
                },
                new MetroStation
                {
                    Id = "metro_d",
                    Name = "Metro D",
                    Position = new MetroPosition { X = 0, Z = 800 },
                    Lines = ["metro_1"]
                },
                new MetroStation
                {
                    Id = "train_inside",
                    Name = "Central Railway",
                    Position = new MetroPosition { X = 500, Z = 400 },
                    Lines = ["train_1"]
                },
                new MetroStation
                {
                    Id = "train_outside",
                    Name = "Outside Connection",
                    Position = new MetroPosition { X = 50000, Z = 40000 },
                    Lines = ["train_1"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "metro_1",
                    Name = "Metro 1",
                    Color = "#2f80ed",
                    Mode = "metro",
                    Stops = ["metro_a", "metro_b", "metro_c", "metro_d"],
                    PathPoints =
                    [
                        new MetroPathPoint { X = 0, Z = 0 },
                        new MetroPathPoint { X = 1000, Z = 0 },
                        new MetroPathPoint { X = 1000, Z = 800 },
                        new MetroPathPoint { X = 0, Z = 800 }
                    ]
                },
                new MetroLine
                {
                    Id = "train_1",
                    Name = "Intercity Railway",
                    Color = "#555b60",
                    Mode = "train",
                    Stops = ["train_inside", "train_outside"],
                    PathPoints =
                    [
                        new MetroPathPoint { X = 100, Z = 400 },
                        new MetroPathPoint { X = 500, Z = 400 },
                        new MetroPathPoint { X = 900, Z = 400 },
                        new MetroPathPoint { X = 50000, Z = 40000 }
                    ]
                }
            ]
        }
    };
}

static void OldJsonWithoutPathPointsStillRenders()
{
    RenderedSample rendered = LoadAndRenderSample("sample-metro-small.json");
    MetroLine line = rendered.Document.Network!.Lines!.Single();
    Assert(line.PathPoints is not null, "Missing pathPoints did not normalize to an empty list.");
    Assert(line.PathPoints!.Count == 0, "Old sample unexpectedly loaded pathPoints.");
    XElement route = GetRouteElements(rendered.Xml).Single();
    Assert((string?)route.Attribute("data-route-source") == "stops", "Old sample route did not render from stops.");
}

static void GeographicUsesPathPointsWhenEnabled()
{
    MetroExportDocument document = new()
    {
        City = new CityInfo { Name = "Path Test City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "A",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_path"]
                },
                new MetroStation
                {
                    Id = "station_b",
                    Name = "B",
                    Position = new MetroPosition { X = 100, Z = 0 },
                    Lines = ["line_path"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_path",
                    Name = "Path Line",
                    Color = "#D71920",
                    Stops = ["station_a", "station_b"],
                    PathPoints =
                    [
                        new MetroPathPoint { X = 0, Z = 0 },
                        new MetroPathPoint { X = 50, Z = 100 },
                        new MetroPathPoint { X = 100, Z = 0 }
                    ]
                }
            ]
        }
    };

    XDocument stopsXml = XDocument.Parse(new MetroSvgRenderer().Render(document).Svg);
    XElement stopsRoute = GetRouteElements(stopsXml).Single();
    Assert((string?)stopsRoute.Attribute("data-route-source") == "stops", "Path points were used even though UsePathPoints was not enabled.");
    Assert(SplitPoints((string?)stopsRoute.RouteGeometryPoints()).Count() == 2, "Stops route did not contain two station points.");

    SvgRenderOptions pathOptions = new() { UsePathPoints = true };
    XDocument pathXml = XDocument.Parse(new MetroSvgRenderer().Render(document, pathOptions).Svg);
    XElement pathRoute = GetRouteElements(pathXml).Single();
    Assert((string?)pathRoute.Attribute("data-route-source") == "pathPoints", "Geographic route did not use pathPoints when enabled.");
    Assert(SplitPoints((string?)pathRoute.RouteGeometryPoints()).Count() == 3, "Path route did not preserve the three path points.");
}

static void PathPointsDeduplicationNormalizesConsecutiveDuplicates()
{
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-pathpoints.json");
    MetroLoadResult loadResult = MetroJsonLoader.LoadFromFile(samplePath);
    Assert(loadResult.IsValid, string.Join(Environment.NewLine, loadResult.Errors));
    MetroLine line = loadResult.Document!.Network!.Lines!.Single();
    Assert(line.PathPoints is not null, "Path point sample did not load pathPoints.");
    Assert(line.PathPoints!.Count == 4, $"Expected duplicate path point to be removed, but found {line.PathPoints.Count} pathPoints.");

    SvgRenderOptions options = new() { UsePathPoints = true };
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(loadResult.Document, options).Svg);
    XElement route = GetRouteElements(xml).Single();
    Assert((string?)route.Attribute("data-route-source") == "pathPoints", "Path point sample did not render from pathPoints when enabled.");
    Assert(SplitPoints((string?)route.RouteGeometryPoints()).Count() == 4, "Rendered path point route did not use the normalized path point count.");
}

static void RendererRemovesDuplicatePathPoints()
{
    MetroExportDocument document = CreatePathPointCleanupDocument(
    [
        new MetroPathPoint { X = 0, Z = 0 },
        new MetroPathPoint { X = 10, Z = 0 },
        new MetroPathPoint { X = 10.0001, Z = 0.0001 },
        new MetroPathPoint { X = 20, Z = 10 },
        new MetroPathPoint { X = 30, Z = 0 }
    ]);

    MetroLine line = document.Network!.Lines!.Single();
    int originalCount = line.PathPoints!.Count;
    SvgRenderOptions options = new()
    {
        UsePathPoints = true,
        MinPathSegmentLength = 0.01,
        PathPointSimplificationTolerance = 0.01
    };

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    XElement route = GetRouteElements(xml).Single();

    Assert((string?)route.Attribute("data-route-source") == "pathPoints", "Duplicate cleanup route did not use pathPoints.");
    Assert(ReadInt(route.Attribute("data-path-point-count")) == originalCount, "Original path point count was not recorded.");
    Assert(ReadInt(route.Attribute("data-cleaned-path-point-count")) == 4, "Consecutive near-duplicate path point was not removed.");
    Assert(line.PathPoints.Count == originalCount, "Renderer mutated the original pathPoints list.");
}

static void RendererSimplifiesNearlyCollinearPathPoints()
{
    MetroExportDocument document = CreatePathPointCleanupDocument(
    [
        new MetroPathPoint { X = 0, Z = 0 },
        new MetroPathPoint { X = 25, Z = 0.1 },
        new MetroPathPoint { X = 50, Z = -0.1 },
        new MetroPathPoint { X = 75, Z = 0.1 },
        new MetroPathPoint { X = 100, Z = 0 }
    ]);

    SvgRenderOptions options = new()
    {
        UsePathPoints = true,
        MinPathSegmentLength = 0.01,
        PathPointSimplificationTolerance = 1
    };

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    XElement route = GetRouteElements(xml).Single();

    Assert(ReadInt(route.Attribute("data-path-point-count")) == 5, "Original nearly-collinear path point count was not recorded.");
    Assert(ReadInt(route.Attribute("data-cleaned-path-point-count")) == 2, "Nearly-collinear path points were not simplified.");
    Assert(SplitPoints((string?)route.RouteGeometryPoints()).Count() == 2, "Simplified path did not render with two points.");
}

static void RendererPreservesFirstAndLastPathPoints()
{
    MetroExportDocument document = CreatePathPointCleanupDocument(
    [
        new MetroPathPoint { X = 0, Z = 0 },
        new MetroPathPoint { X = 0.1, Z = 0.1 },
        new MetroPathPoint { X = 0.2, Z = 0.2 },
        new MetroPathPoint { X = 100, Z = 200 }
    ]);

    SvgRenderOptions options = new()
    {
        UsePathPoints = true,
        MinPathSegmentLength = 10,
        PathPointSimplificationTolerance = 1,
        Width = 640,
        Height = 480,
        Padding = 64,
        Margin = 64,
        LegendWidth = 120
    };

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    XElement route = GetRouteElements(xml).Single();
    List<(double X, double Y)> points = SplitPoints((string?)route.RouteGeometryPoints()).ToList();

    Assert(points.Count == 2, "First/last preservation test expected the cleaned path to contain two rendered points.");
    Assert(points[0].X < points[^1].X, "Cleaned path did not keep the original first point before the last point.");
    Assert(points[0].Y > points[^1].Y, "Cleaned path did not preserve the original high-Z last point.");
}

static void RendererSplitsSuspiciousPathPointJumps()
{
    MetroExportDocument document = CreatePathPointCleanupDocument(
    [
        new MetroPathPoint { X = 0, Z = 0 },
        new MetroPathPoint { X = 10, Z = 0.1 },
        new MetroPathPoint { X = 20, Z = -0.1 },
        new MetroPathPoint { X = 30, Z = 0.1 },
        new MetroPathPoint { X = 40, Z = 0 },
        new MetroPathPoint { X = 1000, Z = 1000 },
        new MetroPathPoint { X = 1010, Z = 1000.1 },
        new MetroPathPoint { X = 1020, Z = 999.9 },
        new MetroPathPoint { X = 1030, Z = 1000.1 },
        new MetroPathPoint { X = 1040, Z = 1000 }
    ]);

    int originalCount = document.Network!.Lines!.Single().PathPoints!.Count;
    SvgRenderOptions options = new()
    {
        UsePathPoints = true,
        Width = 1200,
        Height = 800,
        Padding = 80,
        Margin = 80,
        LegendWidth = 240
    };

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    IReadOnlyList<XElement> routes = GetRouteElements(xml);

    Assert(routes.Count == 2, $"Suspicious jump should split the route into two polylines, but found {routes.Count}.");
    foreach (XElement route in routes)
    {
        Assert((string?)route.Attribute("data-route-source") == "pathPoints", "Split route did not keep pathPoints as the source.");
        Assert(ReadInt(route.Attribute("data-path-point-count")) == originalCount, "Original path point count diagnostic was not preserved on split routes.");
        Assert(ReadInt(route.Attribute("data-cleaned-path-point-count")) < originalCount, "Suspicious jump test expected path simplification to reduce the point count.");
        Assert(ReadInt(route.Attribute("data-suspicious-jump-count")) == 1, "Suspicious jump diagnostic count was not emitted.");
        Assert(ReadDouble(route.Attribute("data-path-reduction-ratio")) > 0, "Reduction ratio diagnostic was not emitted.");
        Assert(ReadDouble(route.Attribute("data-max-path-segment-length")) > 0, "Max segment length diagnostic was not emitted.");
        Assert((string?)route.Attribute("data-route-part-count") == "2", "Split route did not record route part count.");
        Assert(MaxSegmentLength(SplitPoints((string?)route.RouteGeometryPoints()).ToList()) < 300, "A split route still contains the suspicious long jump.");
    }

    AssertValidSvg(xml, "suspicious path point jump SVG");
}

static void ParallelCorridorOffsetIsOffByDefault()
{
    MetroExportDocument document = CreateParallelCorridorDocument(
        [new MetroPathPoint { X = 0, Z = 0 }, new MetroPathPoint { X = 50, Z = 0 }, new MetroPathPoint { X = 100, Z = 0 }],
        [new MetroPathPoint { X = 0, Z = 0 }, new MetroPathPoint { X = 50, Z = 0 }, new MetroPathPoint { X = 100, Z = 0 }]);
    SvgRenderOptions options = CreateCorridorTestOptions(enableOffset: false);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    IReadOnlyList<XElement> routes = GetRouteElements(xml);

    Assert(routes.Count == 2, $"Default corridor rendering should keep two route polylines, but found {routes.Count}.");
    Assert(routes.All(route => route.Attribute("data-parallel-corridor-offset") is null), "Parallel corridor debug attributes appeared while the option was disabled.");
    Assert((string?)routes[0].RouteGeometryPoints() == (string?)routes[1].RouteGeometryPoints(), "Overlapping routes changed while parallel corridor offset was disabled.");
}

static void ParallelCorridorOffsetSeparatesOverlappingLines()
{
    MetroExportDocument document = CreateParallelCorridorDocument(
        [new MetroPathPoint { X = 0, Z = 0 }, new MetroPathPoint { X = 50, Z = 0 }, new MetroPathPoint { X = 100, Z = 0 }],
        [new MetroPathPoint { X = 0, Z = 0 }, new MetroPathPoint { X = 50, Z = 0 }, new MetroPathPoint { X = 100, Z = 0 }]);
    SvgRenderOptions options = CreateCorridorTestOptions(enableOffset: true);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    IReadOnlyList<XElement> routes = GetRouteElements(xml);
    IReadOnlyList<XElement> offsetRoutes = routes
        .Where(route => (string?)route.Attribute("data-parallel-corridor-offset") == "true")
        .ToList();

    Assert(offsetRoutes.Count == 4, $"Expected four offset segment fragments for two overlapping two-segment routes, but found {offsetRoutes.Count}.");
    Assert(offsetRoutes.All(route => !string.IsNullOrWhiteSpace((string?)route.Attribute("data-corridor-id"))), "Offset routes did not include corridor ids.");
    Assert(offsetRoutes.All(route => ReadInt(route.Attribute("data-corridor-member-count")) == 2), "Two-line corridor did not record member count 2.");
    Assert(offsetRoutes.Select(route => (string?)route.RouteGeometryPoints()).Distinct(StringComparer.Ordinal).Count() > 2, "Offset routes did not separate overlapping geometry.");
    AssertValidSvg(xml, "parallel two-line corridor SVG");
}

static void ParallelCorridorOffsetCentersThreeSharedServices()
{
    MetroExportDocument document = CreateParallelCorridorDocument(
        [new MetroPathPoint { X = 0, Z = 0 }, new MetroPathPoint { X = 50, Z = 0 }, new MetroPathPoint { X = 100, Z = 0 }],
        [new MetroPathPoint { X = 0, Z = 0 }, new MetroPathPoint { X = 50, Z = 0 }, new MetroPathPoint { X = 100, Z = 0 }],
        [new MetroPathPoint { X = 0, Z = 0 }, new MetroPathPoint { X = 50, Z = 0 }, new MetroPathPoint { X = 100, Z = 0 }]);
    SvgRenderOptions options = CreateCorridorTestOptions(enableOffset: true);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    List<double> offsetIndexes = GetRouteElements(xml)
        .Where(route => (string?)route.Attribute("data-parallel-corridor-offset") == "true")
        .Select(route => ReadDouble(route.Attribute("data-corridor-offset-index")))
        .Distinct()
        .OrderBy(value => value)
        .ToList();
    List<double> offsetPixels = GetRouteElements(xml)
        .Where(route => (string?)route.Attribute("data-parallel-corridor-offset") == "true")
        .Select(route => ReadDouble(route.Attribute("data-corridor-offset-px")))
        .Distinct()
        .OrderBy(value => value)
        .ToList();

    Assert(offsetIndexes.SequenceEqual([-1, 0, 1]), $"Three-line corridor offsets were not centered: {string.Join(", ", offsetIndexes)}.");
    Assert(offsetPixels.Count == 3 && offsetPixels[0] < 0 && Math.Abs(offsetPixels[1]) < 0.001 && offsetPixels[2] > 0, "Three-line corridor pixel offsets were not centered around zero.");
}

static void ParallelCorridorOffsetDetectsReverseDirectionSharing()
{
    MetroExportDocument document = CreateParallelCorridorDocument(
        [new MetroPathPoint { X = 0, Z = 0 }, new MetroPathPoint { X = 50, Z = 0 }, new MetroPathPoint { X = 100, Z = 0 }],
        [new MetroPathPoint { X = 100, Z = 0 }, new MetroPathPoint { X = 50, Z = 0 }, new MetroPathPoint { X = 0, Z = 0 }]);
    SvgRenderOptions options = CreateCorridorTestOptions(enableOffset: true);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    int offsetRouteCount = GetRouteElements(xml)
        .Count(route => (string?)route.Attribute("data-parallel-corridor-offset") == "true");

    Assert(offsetRouteCount == 4, $"Reverse-direction shared corridor expected four offset fragments, but found {offsetRouteCount}.");
}

static void ParallelCorridorOffsetIgnoresNearbyNonOverlappingSegments()
{
    MetroExportDocument document = CreateParallelCorridorDocument(
        [new MetroPathPoint { X = 0, Z = 0 }, new MetroPathPoint { X = 50, Z = 0 }, new MetroPathPoint { X = 100, Z = 0 }],
        [new MetroPathPoint { X = 145, Z = 0 }, new MetroPathPoint { X = 195, Z = 0 }, new MetroPathPoint { X = 245, Z = 0 }]);
    SvgRenderOptions options = CreateCorridorTestOptions(enableOffset: true);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    Assert(GetRouteElements(xml).All(route => route.Attribute("data-corridor-id") is null), "Non-overlapping nearby segments were incorrectly grouped into a shared corridor.");
}

static void ParallelCorridorOffsetTapersAtStations()
{
    MetroExportDocument document = CreateParallelCorridorDocument(
        [new MetroPathPoint { X = 0, Z = 0 }, new MetroPathPoint { X = 50, Z = 0 }, new MetroPathPoint { X = 100, Z = 0 }],
        [new MetroPathPoint { X = 0, Z = 0 }, new MetroPathPoint { X = 50, Z = 0 }, new MetroPathPoint { X = 100, Z = 0 }]);

    SvgRenderOptions noOffsetOptions = CreateCorridorTestOptions(enableOffset: false);
    XDocument noOffsetXml = XDocument.Parse(new MetroSvgRenderer().Render(document, noOffsetOptions).Svg);
    List<(double X, double Y)> originalLinePoints = SplitPoints((string?)GetRouteElements(noOffsetXml)
        .First(route => (string?)route.Attribute("data-line-id") == "line_1")
        .RouteGeometryPoints()).ToList();

    SvgRenderOptions offsetOptions = CreateCorridorTestOptions(enableOffset: true);
    XDocument offsetXml = XDocument.Parse(new MetroSvgRenderer().Render(document, offsetOptions).Svg);
    XElement firstOffsetFragment = GetRouteElements(offsetXml)
        .First(route => (string?)route.Attribute("data-line-id") == "line_1"
            && (string?)route.Attribute("data-parallel-corridor-offset") == "true");
    List<(double X, double Y)> offsetFragmentPoints = SplitPoints((string?)firstOffsetFragment.RouteGeometryPoints()).ToList();

    AssertAlmostEqual(offsetFragmentPoints[0].X, originalLinePoints[0].X, "Corridor offset did not taper to the station X.");
    AssertAlmostEqual(offsetFragmentPoints[0].Y, originalLinePoints[0].Y, "Corridor offset did not taper to the station Y.");
    Assert(Distance(offsetFragmentPoints[1], originalLinePoints[1]) > 1, "Corridor offset did not separate away from the station.");
}

static void ServiceFamilyMergeCombinesChineseServiceVariants()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10_express", "10号线（特快）", ["station_airport", "station_sports"], GeneratePathPoints(8, 0)),
        new ServiceLineSpec("line_10_rapid", "10号线（大站快车）", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(12, 0)));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateFamilyTestOptions()).Svg);
    IReadOnlyList<XElement> routes = GetRouteElements(xml);

    Assert(routes.Count == 1, $"Merged Chinese service family should render one route, but found {routes.Count}.");
    XElement route = routes.Single();
    Assert((string?)route.Attribute("data-display-family-key") == "10号线", "Chinese family key was not normalized to 10号线.");
    Assert(ReadInt(route.Attribute("data-display-family-member-count")) == 2, "Chinese service family did not record two members.");
    Assert((string?)route.Attribute("data-display-family-merged") == "true", "Chinese service family did not mark merged route.");
    AssertSvgContains(xml.ToString(), "特快", "Chinese family legend");
    AssertSvgContains(xml.ToString(), "大站快车", "Chinese family legend");
    AssertValidSvg(xml, "Chinese service family SVG");
}

static void ServiceFamilyMergeKeepsDifferentLinesSeparate()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10", "10号线", ["station_airport", "station_sports"], GeneratePathPoints(8, 0)),
        new ServiceLineSpec("line_11", "11号线", ["station_airport", "station_sports"], GeneratePathPoints(8, 12)));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateFamilyTestOptions()).Svg);
    IReadOnlyList<XElement> routes = GetRouteElements(xml);

    Assert(routes.Count == 2, $"Different line families should render two routes, but found {routes.Count}.");
    Assert(routes.All(route => ReadInt(route.Attribute("data-display-family-member-count")) == 1), "Different line families were unexpectedly merged.");
    Assert(routes.Select(route => (string?)route.Attribute("data-display-family-key")).OrderBy(value => value).SequenceEqual(["10号线", "11号线"]), "Different line family keys were unexpected.");
}

static void ServiceFamilyMergeSupportsEnglishBracketVariants()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10_express", "Line 10 (Express)", ["station_airport", "station_sports"], GeneratePathPoints(8, 0)),
        new ServiceLineSpec("line_10_local", "Line 10 (Local)", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(10, 0)));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateFamilyTestOptions()).Svg);
    XElement route = GetRouteElements(xml).Single();

    Assert((string?)route.Attribute("data-display-family-key") == "Line 10", "English family key was not normalized to Line 10.");
    AssertSvgContains(xml.ToString(), "Express", "English family legend");
    AssertSvgContains(xml.ToString(), "Local", "English family legend");
}

static void ServiceFamilyMergeChoosesDensestPathAsPrimary()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_a", "10号线（短线）", ["station_airport", "station_sports"], GeneratePathPoints(10, 0)),
        new ServiceLineSpec("line_b", "10号线（长线）", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(100, 0)));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateFamilyTestOptions()).Svg);
    XElement route = GetRouteElements(xml).Single();

    Assert((string?)route.Attribute("data-display-family-primary-line-id") == "line_b", "Service family did not choose the pathPoints-densest line as primary.");
    Assert((string?)route.Attribute("data-line-id") == "line_b", "Rendered route did not use the primary line id.");
}

static void ServiceFamilyLegendShowsVariantStopPatterns()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10_express", "10号线（机场快线-特快）", ["station_airport", "station_sports"], GeneratePathPoints(8, 0)),
        new ServiceLineSpec("line_10_rapid", "10号线（机场快线-大站快车）", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(12, 0)));

    string svg = new MetroSvgRenderer().Render(document, CreateFamilyTestOptions()).Svg;
    XDocument xml = XDocument.Parse(svg);

    AssertSvgContains(svg, "机场快线-特快: 2 stops, 机场北 -&gt; 体育西路", "Service family variant legend");
    AssertSvgContains(svg, "机场快线-大站快车: 3 stops, 机场北 -&gt; 体育西路", "Service family variant legend");
    AssertValidSvg(xml, "Service family legend SVG");
}

static void SharedCorridorStyleIsOffByDefault()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10", "10号线", ["station_airport", "station_sports"], GeneratePathPoints(8, 0)),
        new ServiceLineSpec("line_18", "18号线", ["station_airport", "station_sports"], GeneratePathPoints(8, 0)));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateFamilyTestOptions()).Svg);

    Assert(!HasSharedCorridorStyle(xml), "Shared corridor style appeared while the option was disabled.");
}

static void SharedCorridorStyleBuildsOneContinuousRun()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10", "10号线", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(8, 0)),
        new ServiceLineSpec("line_18", "18号线", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(8, 0)));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateCompositeTestOptions()).Svg);
    IReadOnlyList<XElement> sharedRoutes = GetSharedCorridorRouteElements(xml);
    List<string> runIds = sharedRoutes
        .Select(route => (string?)route.Attribute("data-shared-corridor-run-id") ?? string.Empty)
        .Distinct(StringComparer.Ordinal)
        .ToList();

    Assert(runIds.Count == 1, $"Long shared corridor should render as one continuous run, but found {runIds.Count} runs.");
    Assert(sharedRoutes.Count == 2, $"Shanghai-like shared corridor should render two continuous layers, but found {sharedRoutes.Count} route elements.");
    Assert(sharedRoutes.All(route => (string?)route.Attribute("data-shared-corridor-style") == "shanghai-like-continuous"), "Shared corridor did not use the continuous Shanghai-like style marker.");
    Assert(sharedRoutes.Any(route => (string?)route.Attribute("data-shared-corridor-layer") == "corridor-base"), "Shared corridor did not include a corridor base layer.");
    Assert(sharedRoutes.Any(route => (string?)route.Attribute("data-shared-corridor-layer") == "inner-band"), "Shared corridor did not include an inner band layer.");
    Assert(sharedRoutes.All(route => ReadInt(route.Attribute("data-shared-corridor-point-count")) >= 8), "Shared corridor run did not preserve the continuous path points.");
    Assert(sharedRoutes.All(route => (string?)route.Attribute("data-shared-corridor-family-a") == "10号线"), "Shared corridor family A was not stable by display name.");
    Assert(sharedRoutes.All(route => (string?)route.Attribute("data-shared-corridor-family-b") == "18号线"), "Shared corridor family B was not stable by display name.");
    AssertValidSvg(xml, "continuous shared corridor SVG");
}

static void SharedCorridorStyleIgnoresNearbyNonOverlappingFamilies()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10", "10号线", ["station_airport", "station_sports"], GeneratePathPoints(8, 0)),
        new ServiceLineSpec("line_18", "18号线", ["station_airport", "station_sports"], GeneratePathPoints(8, 0).Select(point => new MetroPathPoint { X = point.X + 145, Z = point.Z }).ToList()));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateCompositeTestOptions()).Svg);

    Assert(!HasSharedCorridorStyle(xml), "Nearby non-overlapping families incorrectly produced shared corridor style.");
}

static void SharedCorridorStyleDetectsReverseDirectionSharing()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10", "10号线", ["station_airport", "station_sports"], GeneratePathPoints(8, 0)),
        new ServiceLineSpec("line_18", "18号线", ["station_sports", "station_airport"], GeneratePathPoints(8, 0).AsEnumerable().Reverse().ToList()));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateCompositeTestOptions()).Svg);

    Assert(HasSharedCorridorStyle(xml), "Reverse-direction shared corridor did not produce shared corridor style.");
}

static void SharedCorridorStyleEndsWhenFamilySetChanges()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10", "10号线", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(8, 0)),
        new ServiceLineSpec("line_18", "18号线", ["station_airport", "station_mid"], GeneratePathPoints(4, 0).Select(point => new MetroPathPoint { X = point.X * 0.5, Z = point.Z }).ToList()),
        new ServiceLineSpec("line_22", "22号线", ["station_mid", "station_sports"], GeneratePathPoints(5, 0).Select(point => new MetroPathPoint { X = 50 + point.X * 0.5, Z = point.Z }).ToList()));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateCompositeTestOptions()).Svg);
    List<string> runIds = GetSharedCorridorRouteElements(xml)
        .Select(route => (string?)route.Attribute("data-shared-corridor-run-id") ?? string.Empty)
        .Distinct(StringComparer.Ordinal)
        .OrderBy(value => value, StringComparer.Ordinal)
        .ToList();

    Assert(runIds.Count == 2, $"Family-set changes should split the shared corridor into two runs, but found {runIds.Count}.");
}

static void SharedCorridorStyleSkipsThreeFamilyCorridors()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10", "10号线", ["station_airport", "station_sports"], GeneratePathPoints(8, 0)),
        new ServiceLineSpec("line_18", "18号线", ["station_airport", "station_sports"], GeneratePathPoints(8, 0)),
        new ServiceLineSpec("line_22", "22号线", ["station_airport", "station_sports"], GeneratePathPoints(8, 0)));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateCompositeTestOptions()).Svg);

    Assert(!HasSharedCorridorStyle(xml), "Three-family corridor should not produce v1 shared corridor style.");
    Assert(xml.Descendants().Any(element => (string?)element.Attribute("data-shared-corridor-skipped") == "too-many-families"), "Three-family corridor did not emit the too-many-families debug skip attribute.");
}

static void SharedCorridorStyleIgnoresSameFamilyVariants()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10_express", "10号线（特快）", ["station_airport", "station_sports"], GeneratePathPoints(8, 0)),
        new ServiceLineSpec("line_10_local", "10号线（大站快车）", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(8, 0)));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateCompositeTestOptions()).Svg);
    IReadOnlyList<XElement> routes = GetRouteElements(xml);

    Assert(!HasSharedCorridorStyle(xml), "Same-family variants should be merged before shared corridor detection.");
    Assert(routes.Select(route => (string?)route.Attribute("data-display-family-key")).Distinct(StringComparer.Ordinal).SequenceEqual(["10号线"]), "Same-family variants were not reduced to one display family.");
}

static void GeographicCorridorPipelineKeepsSingleFamilyContinuous()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10", "10号线", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(24, 0)));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateCompositeTestOptions()).Svg);
    IReadOnlyList<XElement> normalRoutes = GetRouteElements(xml)
        .Where(route => (string?)route.Attribute("data-corridor-run-layer") == "normal-base")
        .ToList();

    Assert(normalRoutes.Count == 1, $"Single-family continuous path should render as one normal run, but found {normalRoutes.Count}.");
    Assert(SplitPoints((string?)normalRoutes.Single().RouteGeometryPoints()).Count() == 24, "Single-family continuous run did not preserve the path points.");
}

static void GeographicCorridorPipelineKeepsNormalStrokeWidthConsistent()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10", "10号线", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(24, 0)));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateCompositeTestOptions()).Svg);
    List<double> normalWidths = GetRouteElements(xml)
        .Where(route => (string?)route.Attribute("data-corridor-run-layer") == "normal-base")
        .Select(ReadStrokeWidth)
        .Distinct()
        .ToList();

    Assert(normalWidths.SequenceEqual([14]), $"Normal route stroke widths were not consistent: {string.Join(", ", normalWidths)}.");
}

static void SharedCorridorStyleMergesNearTouchingRuns()
{
    List<MetroPathPoint> pathPoints =
    [
        new() { X = 0, Z = 0 },
        new() { X = 50, Z = 0 },
        new() { X = 55, Z = 0 },
        new() { X = 105, Z = 0 }
    ];
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10", "10号线", ["station_airport", "station_mid", "station_sports"], pathPoints),
        new ServiceLineSpec("line_18", "18号线", ["station_airport", "station_mid", "station_sports"], pathPoints));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateCompositeTestOptions()).Svg);
    List<string> runIds = GetSharedCorridorRouteElements(xml)
        .Select(route => (string?)route.Attribute("data-shared-corridor-run-id") ?? string.Empty)
        .Distinct(StringComparer.Ordinal)
        .ToList();

    Assert(runIds.Count == 1, $"Near-touching shared corridor fragments should merge into one visual run, but found {runIds.Count}.");
}

static void CorridorStyleWidthsUseNormalizedTokens()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10", "10号线", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(12, 0)),
        new ServiceLineSpec("line_18", "18号线", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(12, 0)));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateCompositeTestOptions()).Svg);
    IReadOnlyList<XElement> sharedRoutes = GetSharedCorridorRouteElements(xml);
    double sharedOuterWidth = sharedRoutes
        .Where(route => (string?)route.Attribute("data-shared-corridor-layer") == "corridor-base")
        .Select(ReadStrokeWidth)
        .Single();
    double sharedInnerWidth = sharedRoutes
        .Where(route => (string?)route.Attribute("data-shared-corridor-layer") == "inner-band")
        .Select(ReadStrokeWidth)
        .Single();

    AssertAlmostEqual(sharedOuterWidth, 14, "Shared corridor total width should match the normal route width token.");
    Assert(sharedInnerWidth > 3 && sharedInnerWidth < sharedOuterWidth, "Shared corridor inner band should be narrower than the base corridor.");
}

static void StationMarkersUseReadableWhiteFill()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10", "10号线", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(12, 0)));

    string svg = new MetroSvgRenderer().Render(document, CreateCompositeTestOptions()).Svg;
    XDocument xml = XDocument.Parse(svg);

    Assert(svg.Contains(".station { fill: #ffffff;", StringComparison.Ordinal), "Station markers should use a white fill for metro-map readability.");
    Assert(xml.Descendants().Any(element => element.Name.LocalName == "circle" && element.Attribute("data-marker-stroke-width") is not null), "Station marker stroke width was not exposed for visual diagnostics.");
}

static void StationRouteAnchoringProjectsOrdinaryStationsToRouteSegments()
{
    MetroExportDocument document = CreateStationAnchorDocument(
        new StationAnchorSpec("station_a", 50, 8, ["line_10"]),
        [new ServiceLineSpec("line_10", "10号线", ["station_a"], [new MetroPathPoint { X = 0, Z = 0 }, new MetroPathPoint { X = 100, Z = 0 }])]);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateAnchorTestOptions()).Svg);
    XElement station = GetStationCircle(xml, "station_a");

    Assert((string?)station.Attribute("data-station-anchor") == "route-projection", "Ordinary station was not anchored to the route projection.");
    Assert((string?)station.Attribute("data-station-anchor-applied") == "true", "Ordinary station anchor was not applied.");
    Assert(ReadDouble(station.Attribute("data-station-anchor-distance")) > 0, "Station anchor distance should show the raw-to-route correction.");
}

static void StationRouteAnchoringFallsBackWhenRouteIsTooFar()
{
    MetroExportDocument document = CreateStationAnchorDocument(
        new StationAnchorSpec("station_a", 50, 80, ["line_10"]),
        [new ServiceLineSpec("line_10", "10号线", ["station_a"], [new MetroPathPoint { X = 0, Z = 0 }, new MetroPathPoint { X = 100, Z = 0 }])]);

    SvgRenderOptions options = CreateAnchorTestOptions(stationRouteAnchorMaxDistance: 10);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    XElement station = GetStationCircle(xml, "station_a");

    Assert((string?)station.Attribute("data-station-anchor") == "raw", "Too-far station should keep its raw render position.");
    Assert((string?)station.Attribute("data-station-anchor-fallback") == "too-far", "Too-far station did not record a clear fallback reason.");
}

static void StationRouteAnchoringPrefersSegmentProjectionOverPathPoint()
{
    MetroExportDocument document = CreateStationAnchorDocument(
        new StationAnchorSpec("station_a", 50, 6, ["line_10"]),
        [new ServiceLineSpec("line_10", "10号线", ["station_a"], [new MetroPathPoint { X = 0, Z = 0 }, new MetroPathPoint { X = 100, Z = 0 }])]);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateAnchorTestOptions()).Svg);
    XElement station = GetStationCircle(xml, "station_a");
    XElement route = GetRouteElements(xml).Single();
    List<(double X, double Y)> routePoints = SplitPoints((string?)route.RouteGeometryPoints()).ToList();
    double stationX = ReadDouble(station.Attribute("cx"));

    Assert(Math.Abs(stationX - routePoints[0].X) > 20, "Station anchor incorrectly snapped to the first path point.");
    Assert(Math.Abs(stationX - routePoints[^1].X) > 20, "Station anchor incorrectly snapped to the last path point.");
}

static void StationRouteAnchoringAveragesCloseInterchangeAnchors()
{
    MetroExportDocument document = CreateStationAnchorDocument(
        new StationAnchorSpec("station_a", 50, 50, ["line_10", "line_18"], IsInterchange: true),
        [
            new ServiceLineSpec("line_10", "10号线", ["station_a"], [new MetroPathPoint { X = 0, Z = 48 }, new MetroPathPoint { X = 100, Z = 48 }]),
            new ServiceLineSpec("line_18", "18号线", ["station_a"], [new MetroPathPoint { X = 52, Z = 0 }, new MetroPathPoint { X = 52, Z = 100 }])
        ]);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateAnchorTestOptions()).Svg);
    XElement station = GetStationCircle(xml, "station_a");

    Assert((string?)station.Attribute("data-station-anchor") == "multi-family-route-projection", "Close interchange anchors should use a multi-family route projection.");
    Assert(((string?)station.Attribute("data-station-anchor-family"))?.Contains("10号线", StringComparison.Ordinal) == true, "Interchange anchor did not record the first family.");
    Assert(((string?)station.Attribute("data-station-anchor-family"))?.Contains("18号线", StringComparison.Ordinal) == true, "Interchange anchor did not record the second family.");
}

static void StationRouteAnchoringRejectsSpreadOutInterchangeAnchors()
{
    MetroExportDocument document = CreateStationAnchorDocument(
        new StationAnchorSpec("station_a", 50, 50, ["line_10", "line_18"], IsInterchange: true),
        [
            new ServiceLineSpec("line_10", "10号线", ["station_a"], [new MetroPathPoint { X = 0, Z = 0 }, new MetroPathPoint { X = 100, Z = 0 }]),
            new ServiceLineSpec("line_18", "18号线", ["station_a"], [new MetroPathPoint { X = 0, Z = 100 }, new MetroPathPoint { X = 100, Z = 100 }])
        ]);

    SvgRenderOptions options = CreateAnchorTestOptions(stationRouteAnchorMaxDistance: 500, stationRouteAnchorMultiFamilyMaxSpread: 20);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    XElement station = GetStationCircle(xml, "station_a");

    Assert((string?)station.Attribute("data-station-anchor") == "raw", "Spread-out interchange anchors should keep the raw render position.");
    Assert((string?)station.Attribute("data-station-anchor-fallback") == "multi-family-anchor-spread-too-large", "Spread-out interchange did not record the expected fallback reason.");
}

static void StationRouteAnchoringSharesMarkerAndLabelAnchorMetadata()
{
    MetroExportDocument document = CreateStationAnchorDocument(
        new StationAnchorSpec("station_a", 50, 8, ["line_10"]),
        [new ServiceLineSpec("line_10", "10号线", ["station_a"], [new MetroPathPoint { X = 0, Z = 0 }, new MetroPathPoint { X = 100, Z = 0 }])]);

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateAnchorTestOptions()).Svg);
    XElement station = GetStationCircle(xml, "station_a");
    XElement label = xml
        .Descendants()
        .First(element => element.Name.LocalName == "text"
            && (string?)element.Attribute("data-station-id") == "station_a"
            && ((string?)element.Attribute("class")) == "station-label");

    Assert((string?)label.Attribute("data-station-anchor") == (string?)station.Attribute("data-station-anchor"), "Label did not use the same anchor source metadata as the marker.");
    Assert((string?)label.Attribute("data-station-anchor-distance") == (string?)station.Attribute("data-station-anchor-distance"), "Label did not use the same anchor distance metadata as the marker.");
}

static void ExpressStripeDoesNotChangeBaseRouteWidth()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10_express", "10号线（机场快线-特快）", ["station_airport", "station_sports"], GeneratePathPoints(8, 0)),
        new ServiceLineSpec("line_10_local", "10号线（Local）", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(8, 0)));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateCompositeTestOptions(enableExpressCenterStripe: true)).Svg);
    XElement baseRoute = GetRouteElements(xml).Single(route => (string?)route.Attribute("data-corridor-run-layer") == "normal-base");
    XElement stripe = GetExpressMarkerElements(xml).Single();

    AssertAlmostEqual(ReadStrokeWidth(baseRoute), 14, "Express marker changed the normal base route width.");
    Assert(ReadStrokeWidth(stripe) < ReadStrokeWidth(baseRoute), "Express marker should be an internal stripe, not a wider route.");
}

static void SharedCorridorExpressConflictWritesSkipMarker()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10_express", "10号线（机场快线-特快）", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(12, 0)),
        new ServiceLineSpec("line_18", "18号线", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(12, 0)));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateCompositeTestOptions(enableExpressCenterStripe: true)).Svg);

    Assert(HasSharedCorridorStyle(xml), "Shared express conflict setup did not produce a shared corridor.");
    Assert(GetExpressMarkerElements(xml).Count == 0, "Express stripe should be skipped on fully shared corridor style conflicts.");
    Assert(xml.Descendants().Any(element => (string?)element.Attribute("data-express-marker-skipped") == "shared-corridor-style-conflict"), "Shared corridor express conflict did not emit a skip marker.");
}

static void ExpressCenterStripeMarksExpressFamily()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10_express", "10号线（机场快线-特快）", ["station_airport", "station_sports"], GeneratePathPoints(8, 0)),
        new ServiceLineSpec("line_10_local", "10号线（Local）", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(8, 0)));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateCompositeTestOptions(enableExpressCenterStripe: true)).Svg);
    IReadOnlyList<XElement> stripes = GetExpressMarkerElements(xml);

    Assert(stripes.Count == 1, $"Expected one express center stripe for one merged family, but found {stripes.Count}.");
    Assert((string?)stripes.Single().Attribute("data-express-family") == "10号线", "Express marker did not record the display family key.");
    Assert(HasStationCircle(xml, "station_airport"), "Express center stripe should not remove station circles.");
    AssertValidSvg(xml, "express center stripe SVG");
}

static void ExpressCenterStripeIgnoresOrdinaryFamily()
{
    MetroExportDocument document = CreateServiceFamilyDocument(
        new ServiceLineSpec("line_10", "10号线", ["station_airport", "station_mid", "station_sports"], GeneratePathPoints(8, 0)));

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, CreateCompositeTestOptions(enableExpressCenterStripe: true)).Svg);

    Assert(GetExpressMarkerElements(xml).Count == 0, "Ordinary line family incorrectly received an express center stripe.");
}

static void SizePresetsMapToExpectedDimensions()
{
    Assert(SvgRenderSizePresets.Get(SvgRenderSizePreset.Compact) == new SvgRenderSize(1600, 1000), "Compact preset size changed.");
    Assert(SvgRenderSizePresets.Get(SvgRenderSizePreset.Standard) == new SvgRenderSize(2200, 1400), "Standard preset size changed.");
    Assert(SvgRenderSizePresets.Get(SvgRenderSizePreset.Poster) == new SvgRenderSize(3200, 2000), "Poster preset size changed.");
    Assert(SvgRenderSizePresets.Get(SvgRenderSizePreset.Ultra) == new SvgRenderSize(4200, 2600), "Ultra preset size changed.");
}

static void ExportDirectoryResolverFallsBackToDocuments()
{
    string resolved = ResolveExportDirectoryForTest("   ");
    Assert(resolved == @"C:\Users\Tester\Documents\CS2MetroDiagram", $"Blank export directory should use Documents preset, got {resolved}.");
}

static void ExportDirectoryResolverSupportsCommonPresets()
{
    Assert(ResolveExportDirectoryForTest("documents") == @"C:\Users\Tester\Documents\CS2MetroDiagram", "Documents preset did not resolve.");
    Assert(ResolveExportDirectoryForTest("desktop") == @"C:\Users\Tester\Desktop\CS2MetroDiagram", "Desktop preset did not resolve.");
    Assert(ResolveExportDirectoryForTest("d-drive") == @"D:\CS2MetroDiagram", "D drive preset did not resolve.");
}

static void ExportDirectoryResolverAcceptsQuotedCustomPaths()
{
    string resolved = ResolveExportDirectoryForTest(" \"E:\\Metro Exports\" ");
    Assert(resolved == @"E:\Metro Exports", $"Quoted custom export path was not normalized: {resolved}");
}

static void ExportDirectoryResolverKeepsRelativePathsInsideDefaultFolder()
{
    string resolved = ResolveExportDirectoryForTest("city-tests");
    Assert(resolved == @"C:\Users\Tester\Documents\CS2MetroDiagram\city-tests", $"Relative export directory should stay inside default export folder, got {resolved}.");
}

static string ResolveExportDirectoryForTest(string configuredDirectory)
{
    return ExportDirectoryResolver.ResolveExportDirectory(
        configuredDirectory,
        @"C:\Users\Tester\Documents\CS2MetroDiagram",
        @"C:\Users\Tester\Desktop\CS2MetroDiagram",
        @"C:\Users\Tester",
        @"C:\Temp");
}

static void SnapshotPathBuilderUsesCitySlugAndSharedTimestamp()
{
    DateTime timestamp = new(2026, 5, 29, 23, 15, 30, DateTimeKind.Local);
    ExportSnapshotPaths paths = ExportSnapshotPathBuilder.Build(
        @"D:\CS2MetroDiagram",
        "metro-export.json",
        "metro-export-diagnostics.txt",
        "metro-export",
        "metro-export-diagnostics",
        "My City",
        timestamp);

    Assert(paths.CitySlug == "My-City", $"Unexpected city slug: {paths.CitySlug}");
    Assert(paths.TimestampToken == "20260529-231530", $"Unexpected timestamp token: {paths.TimestampToken}");
    Assert(paths.SnapshotJsonPath.EndsWith(@"exports\metro-export-My-City-20260529-231530.json", StringComparison.Ordinal), "Snapshot JSON file name was incorrect.");
    Assert(paths.SnapshotDiagnosticsPath.EndsWith(@"exports\metro-export-diagnostics-My-City-20260529-231530.txt", StringComparison.Ordinal), "Snapshot diagnostics file name was incorrect.");
}

static void SnapshotPathBuilderFallsBackToUnnamedCity()
{
    ExportSnapshotPaths paths = ExportSnapshotPathBuilder.Build(
        @"D:\CS2MetroDiagram",
        "metro-export.json",
        "metro-export-diagnostics.txt",
        "metro-export",
        "metro-export-diagnostics",
        "   ",
        new DateTime(2026, 5, 29, 23, 20, 10, DateTimeKind.Local));

    Assert(paths.CitySlug == ExportSnapshotPathBuilder.FallbackCitySlug, "Blank city name should fall back to UnnamedCity.");
    Assert(paths.SnapshotJsonPath.Contains(@"exports\metro-export-UnnamedCity-", StringComparison.Ordinal), "Fallback snapshot JSON path did not use UnnamedCity.");
}

static void SnapshotPathBuilderSanitizesInvalidWindowsFilenameCharacters()
{
    string slug = ExportSnapshotPathBuilder.SanitizeCitySlug("  Guang/zhou: Metro* Hub?  ");
    Assert(slug == "Guang-zhou-Metro-Hub", $"City slug was not sanitized as expected: {slug}");
}

static void SnapshotPathBuilderKeepsLatestPathsStableAndSnapshotsUnique()
{
    ExportSnapshotPaths first = ExportSnapshotPathBuilder.Build(
        @"D:\CS2MetroDiagram",
        "metro-export.json",
        "metro-export-diagnostics.txt",
        "metro-export",
        "metro-export-diagnostics",
        "Alpha City",
        new DateTime(2026, 5, 29, 23, 15, 30, DateTimeKind.Local));

    ExportSnapshotPaths second = ExportSnapshotPathBuilder.Build(
        @"D:\CS2MetroDiagram",
        "metro-export.json",
        "metro-export-diagnostics.txt",
        "metro-export",
        "metro-export-diagnostics",
        "Alpha City",
        new DateTime(2026, 5, 29, 23, 20, 10, DateTimeKind.Local));

    Assert(first.LatestJsonPath == @"D:\CS2MetroDiagram\metro-export.json", "Latest JSON path changed unexpectedly.");
    Assert(first.LatestDiagnosticsPath == @"D:\CS2MetroDiagram\metro-export-diagnostics.txt", "Latest diagnostics path changed unexpectedly.");
    Assert(first.SnapshotDirectory == @"D:\CS2MetroDiagram\exports", "Snapshot directory should be under exports.");
    Assert(first.SnapshotJsonPath != second.SnapshotJsonPath, "Snapshots from different timestamps should not overwrite each other.");
    Assert(first.SnapshotDiagnosticsPath != second.SnapshotDiagnosticsPath, "Diagnostics snapshots from different timestamps should not overwrite each other.");
}

static void BezierSamplingHelperReturnsStableCurvePoints()
{
    IReadOnlyList<PathGeometryPoint> points = PathGeometrySampler.SampleCubicBezier(
        new PathGeometryPoint(0, 0),
        new PathGeometryPoint(0, 10),
        new PathGeometryPoint(10, 10),
        new PathGeometryPoint(10, 0),
        intervals: 4);

    Assert(points.Count == 5, "Bezier sampler did not return t=0, 0.25, 0.5, 0.75, 1 points.");
    AssertAlmostEqual(points[0].X, 0, "Bezier start X changed.");
    AssertAlmostEqual(points[0].Z, 0, "Bezier start Z changed.");
    AssertAlmostEqual(points[2].X, 5, "Bezier midpoint X was unexpected.");
    AssertAlmostEqual(points[2].Z, 7.5, "Bezier midpoint Z was unexpected.");
    AssertAlmostEqual(points[^1].X, 10, "Bezier end X changed.");
    AssertAlmostEqual(points[^1].Z, 0, "Bezier end Z changed.");
}

static void PathPointSourceFallbackMetadataLoads()
{
    MetroExportDocument document = CreatePathPointCleanupDocument(
    [
        new MetroPathPoint { X = 0, Z = 0, Source = "RouteSegment.PathTargets", SegmentEntity = "1:1" },
        new MetroPathPoint { X = 50, Z = 25, Source = "RouteSegment.PathElement", SegmentEntity = "2:1" },
        new MetroPathPoint { X = 100, Z = 0, Source = "RouteSegment.CurveElement", SegmentEntity = "3:1" }
    ]);

    MetroLoadResult result = MetroNetworkValidator.ValidateAndNormalize(document);
    MetroLine line = result.Document!.Network!.Lines!.Single();

    Assert(line.PathPoints!.Select(point => point.Source).SequenceEqual(["RouteSegment.PathTargets", "RouteSegment.PathElement", "RouteSegment.CurveElement"]), "Path point source metadata was not preserved.");
    Assert(line.PathPoints!.Select(point => point.SegmentEntity).SequenceEqual(["1:1", "2:1", "3:1"]), "Path point segment entity metadata was not preserved.");

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(result.Document, new SvgRenderOptions { UsePathPoints = true }).Svg);
    XElement route = GetRouteElements(xml).Single();
    Assert((string?)route.Attribute("data-route-source") == "pathPoints", "Fallback source metadata sample did not render from pathPoints.");
}

static void GenericStationNameDetectionCoversDefaultNames()
{
    string[] genericNames =
    [
        "小型地铁广场",
        "现代地铁站",
        "地下地铁站",
        "地铁站",
        "高架地铁站",
        "高架地铁站（小型）",
        "地铁站（高架旁路）",
        "Subway Station",
        "Metro Station",
        "Elevated Metro Station",
        "Metro Station (Elevated Bypass)",
        "Station 1",
        "Station 25"
    ];

    foreach (string name in genericNames)
    {
        Assert(StationLabelClassifier.IsGenericOrFallbackName(name), $"Expected '{name}' to be detected as generic/default.");
    }

    Assert(StationLabelClassifier.IsGenericOrFallbackName("station_a", "station_a"), "Station id fallback was not detected.");
    Assert(!StationLabelClassifier.IsGenericOrFallbackName("Central Park"), "User station name was incorrectly treated as generic.");
    Assert(!StationLabelClassifier.IsGenericOrFallbackName("城东站"), "Named Chinese station was incorrectly treated as generic.");
    Assert(!StationLabelClassifier.IsGenericOrFallbackName("中央站（东）"), "A player name with a bracketed suffix was incorrectly treated as generic.");
    Assert(!StationLabelClassifier.IsGenericOrFallbackName("（小型）"), "A bare bracketed suffix without a base name was incorrectly treated as generic.");
}

static void StationLabelClassifierSeparatesAssetDefaultsFromUserNames()
{
    Assert(StationLabelClassifier.Classify("现代地铁站") == StationNameKind.KnownAssetDefault, "Known CS2 asset station name was not classified as an asset default.");
    Assert(StationLabelClassifier.Classify("Station 12") == StationNameKind.Fallback, "Fallback station name was not classified as fallback.");
    Assert(StationLabelClassifier.Classify("station_a", "station_a") == StationNameKind.Fallback, "Station-id fallback was not classified as fallback.");
    Assert(StationLabelClassifier.Classify("肇庆二中站") == StationNameKind.UserNamed, "Named station was not classified as user-named.");
}

static void VirtualTransferHintsAreOptInAndIgnoreDefaultAssetNames()
{
    MetroExportDocument document = new()
    {
        City = new CityInfo { Name = "Virtual Transfer City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation { Id = "same_a", Name = "肇庆二中站", Position = new MetroPosition { X = 0, Z = 0 }, Lines = ["line_a"] },
                new MetroStation { Id = "same_b", Name = "肇庆二中站", Position = new MetroPosition { X = 24, Z = 0 }, Lines = ["line_b"] },
                new MetroStation { Id = "default_a", Name = "现代地铁站", Position = new MetroPosition { X = 80, Z = 0 }, Lines = ["line_a"] },
                new MetroStation { Id = "default_b", Name = "现代地铁站", Position = new MetroPosition { X = 104, Z = 0 }, Lines = ["line_b"] }
            ],
            Lines =
            [
                new MetroLine { Id = "line_a", Name = "Line A", Color = "#D71920", Stops = ["same_a", "default_a"] },
                new MetroLine { Id = "line_b", Name = "Line B", Color = "#006BB6", Stops = ["same_b", "default_b"] }
            ]
        }
    };

    MetroSvgRenderer renderer = new();
    SvgRenderOptions baseOptions = new()
    {
        Width = 600,
        Height = 400,
        Padding = 80,
        Margin = 80,
        LegendWidth = 140
    };

    XDocument offXml = XDocument.Parse(renderer.Render(document, baseOptions).Svg);
    Assert(!offXml.Descendants().Any(element => (string?)element.Attribute("data-virtual-transfer-hint") == "true"), "Virtual transfer hints should be off by default.");

    XDocument onXml = XDocument.Parse(renderer.Render(document, new SvgRenderOptions
    {
        Width = baseOptions.Width,
        Height = baseOptions.Height,
        Padding = baseOptions.Padding,
        Margin = baseOptions.Margin,
        LegendWidth = baseOptions.LegendWidth,
        EnableVirtualTransferHints = true
    }).Svg);

    List<XElement> hints = onXml.Descendants()
        .Where(element => (string?)element.Attribute("data-virtual-transfer-hint") == "true")
        .ToList();
    Assert(hints.Count == 1, $"Expected one virtual transfer hint for the likely user-named cluster, found {hints.Count}.");
    Assert((string?)hints[0].Attribute("data-station-name") == "肇庆二中站", "Virtual transfer hint was not attached to the user-named station cluster.");
    Assert(!hints.Any(hint => (string?)hint.Attribute("data-station-name") == "现代地铁站"), "Known asset-default station names should not create virtual transfer hints.");
    AssertValidSvg(onXml, "virtual-transfer-hints");
}

static void CrowdedLabelHidingRemovesLowPriorityLabels()
{
    List<MetroStation> stations =
    [
        new MetroStation
        {
            Id = "station_terminal",
            Name = "Central Terminal",
            Position = new MetroPosition { X = 0, Z = 0 },
            Lines = ["line_test"]
        }
    ];
    List<string> stops = ["station_terminal"];
    for (int i = 1; i <= 12; i++)
    {
        string stationId = $"station_crowded_{i}";
        stations.Add(new MetroStation
        {
            Id = stationId,
            Name = i % 2 == 0 ? $"Local Stop {i}" : "现代地铁站",
            Position = new MetroPosition { X = 1 + i * 0.02, Z = 1 + i * 0.02 },
            Lines = ["line_test"]
        });
        stops.Add(stationId);
    }

    stations.Add(new MetroStation
    {
        Id = "station_end",
        Name = "Airport",
        Position = new MetroPosition { X = 200, Z = 160 },
        Lines = ["line_test"]
    });
    stops.Add("station_end");

    MetroExportDocument document = new()
    {
        City = new CityInfo { Name = "Crowded City" },
        Network = new MetroNetwork
        {
            Stations = stations,
            Lines =
            [
                new MetroLine
                {
                    Id = "line_test",
                    Name = "Test Line",
                    Color = "#D71920",
                    Stops = stops
                }
            ]
        }
    };

    SvgRenderOptions options = new()
    {
        Width = 500,
        Height = 360,
        Padding = 80,
        Margin = 80,
        LegendWidth = 140,
        LabelFontSize = 18,
        HideCrowdedLabels = true,
        AlwaysShowTerminals = true
    };

    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);
    int visibleLabels = CountVisibleStationLabels(xml);
    Assert(visibleLabels < stations.Count, $"Crowded label hiding did not reduce labels. Visible={visibleLabels}, stations={stations.Count}.");
    Assert(HasVisibleLabel(xml, "station_terminal"), "High priority terminal label was hidden.");
    Assert(stations.All(station => HasStationCircle(xml, station.Id!)), "One or more station circles were hidden with labels.");

    SvgRenderOptions hideGenericOptions = new()
    {
        HideGenericStationLabels = true,
        AlwaysShowTerminals = true
    };
    XDocument hiddenGenericXml = XDocument.Parse(new MetroSvgRenderer().Render(document, hideGenericOptions).Svg);
    Assert(!HasVisibleLabel(hiddenGenericXml, "station_crowded_1"), "Generic intermediate label was not hidden by HideGenericStationLabels.");
    Assert(HasVisibleLabel(hiddenGenericXml, "station_terminal"), "Terminal label was hidden by HideGenericStationLabels.");
}

static void MissingStationReferencesReportClearly()
{
    MetroExportDocument document = new()
    {
        City = new CityInfo { Name = "Warning City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "Only Station",
                    Position = new MetroPosition { X = 0, Z = 0 }
                },
                new MetroStation
                {
                    Id = "station_b",
                    Name = "Other Station",
                    Position = new MetroPosition { X = 100, Z = 100 }
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_a",
                    Name = "Broken Line",
                    Color = "#0072BC",
                    Stops = ["station_a", "station_missing", "station_b"]
                }
            ]
        }
    };

    MetroLoadResult result = MetroNetworkValidator.ValidateAndNormalize(document);
    string message = result.Warnings.FirstOrDefault(warning => warning.Contains("station_missing", StringComparison.Ordinal)) ?? string.Empty;
    Assert(message.StartsWith("Missing station reference:", StringComparison.Ordinal), "Missing station reference message was not clear.");

    SvgRenderResult renderResult = new MetroSvgRenderer().Render(result.Document!);
    AssertValidSvg(XDocument.Parse(renderResult.Svg), "missing station reference document");
    Assert(renderResult.Svg.Contains("Broken Line", StringComparison.Ordinal), "Renderer did not preserve the line in the legend.");
}

static void EmptyNetworksAndEmptyLinesDoNotCrash()
{
    MetroLoadResult emptyNetwork = MetroNetworkValidator.ValidateAndNormalize(new MetroExportDocument
    {
        City = new CityInfo { Name = "Empty City" },
        Network = new MetroNetwork
        {
            Stations = [],
            Lines = []
        }
    });

    SvgRenderResult emptySvg = new MetroSvgRenderer().Render(emptyNetwork.Document!);
    AssertValidSvg(XDocument.Parse(emptySvg.Svg), "empty network");
    Assert(emptySvg.Svg.Contains("No metro stations or lines", StringComparison.Ordinal), "Empty network did not render an empty notice.");

    MetroLoadResult emptyLine = MetroNetworkValidator.ValidateAndNormalize(new MetroExportDocument
    {
        City = new CityInfo { Name = "Empty Line City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "Station A",
                    Position = new MetroPosition { X = 0, Z = 0 }
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_empty",
                    Name = "Empty Line",
                    Color = "#D71920",
                    Stops = []
                }
            ]
        }
    });

    Assert(emptyLine.Warnings.Any(warning => warning.Contains("fewer than two valid stops", StringComparison.Ordinal)), "Empty line did not produce a warning.");
    SvgRenderResult emptyLineSvg = new MetroSvgRenderer().Render(emptyLine.Document!);
    AssertValidSvg(XDocument.Parse(emptyLineSvg.Svg), "empty line document");
}

static MetroExportDocument CreatePathPointCleanupDocument(List<MetroPathPoint> pathPoints)
{
    MetroPathPoint first = pathPoints[0];
    MetroPathPoint last = pathPoints[^1];
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Path Cleanup City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_start",
                    Name = "Start",
                    Position = new MetroPosition { X = first.X, Z = first.Z },
                    Lines = ["line_path"]
                },
                new MetroStation
                {
                    Id = "station_end",
                    Name = "End",
                    Position = new MetroPosition { X = last.X, Z = last.Z },
                    Lines = ["line_path"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_path",
                    Name = "Path Cleanup Line",
                    Color = "#D71920",
                    Stops = ["station_start", "station_end"],
                    PathPoints = pathPoints
                }
            ]
        }
    };
}

static MetroExportDocument CreateMinimalDocument(string? cityName)
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = cityName },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "Station A",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_1"]
                },
                new MetroStation
                {
                    Id = "station_b",
                    Name = "Station B",
                    Position = new MetroPosition { X = 100, Z = 0 },
                    Lines = ["line_1"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_1",
                    Name = "Line 1",
                    Color = "#D71920",
                    Stops = ["station_a", "station_b"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateParallelCorridorDocument(params List<MetroPathPoint>[] linePathPoints)
{
    MetroNetwork network = new()
    {
        Stations = [],
        Lines = []
    };

    string[] colors = ["#D71920", "#005EB8", "#00A859", "#F58220", "#7B2CBF"];
    for (int i = 0; i < linePathPoints.Length; i++)
    {
        List<MetroPathPoint> pathPoints = linePathPoints[i];
        MetroPathPoint first = pathPoints[0];
        MetroPathPoint last = pathPoints[^1];
        string lineId = $"line_{i + 1}";
        string startId = $"{lineId}_start";
        string endId = $"{lineId}_end";
        network.Stations.Add(new MetroStation
        {
            Id = startId,
            Name = $"Start {i + 1}",
            Position = new MetroPosition { X = first.X, Z = first.Z },
            Lines = [lineId]
        });
        network.Stations.Add(new MetroStation
        {
            Id = endId,
            Name = $"End {i + 1}",
            Position = new MetroPosition { X = last.X, Z = last.Z },
            Lines = [lineId]
        });
        network.Lines.Add(new MetroLine
        {
            Id = lineId,
            Name = $"Line {i + 1}",
            Color = colors[i % colors.Length],
            Mode = "metro",
            Stops = [startId, endId],
            PathPoints = pathPoints
        });
    }

    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Parallel Corridor City" },
        Network = network
    };
}

static void CoincidentStationSeparationDoesNotDependOnTheProcess()
{
    // Two stations on the same point have no vector to separate along, so the
    // push octant is derived from their ids. That derivation used
    // string.GetHashCode, which .NET seeds per process, and schematic-map
    // layouts drifted between runs as a result. The constants below are
    // hard-coded on purpose: they hold only while the octant depends on the id
    // characters alone.
    MethodInfo stableHash = typeof(MetroSvgRenderer).GetMethod(
        "GetStableOrdinalHash",
        BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("GetStableOrdinalHash is missing.");

    (string Value, uint Hash)[] hashes =
    [
        ("station_a|station_b", 4058514166u),
        ("station_b|station_c", 1687016584u),
        ("平安里|西直门", 3308258150u)
    ];

    foreach ((string value, uint expected) in hashes)
    {
        uint actual = (uint)stableHash.Invoke(null, [value])!;
        Assert(actual == expected, $"Stable ordinal hash of '{value}' was {actual}, expected {expected}.");
    }

    MethodInfo separation = typeof(MetroSvgRenderer).GetMethod(
        "GetSchematicSeparationDirection",
        BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("GetSchematicSeparationDirection is missing.");
    Type pointType = typeof(MetroSvgRenderer).GetNestedType("SvgPoint", BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("SvgPoint is missing.");

    (string First, string Second, int Octant)[] octants =
    [
        ("station_a", "station_b", 6),
        ("station_b", "station_c", 0),
        ("平安里", "西直门", 6)
    ];

    foreach ((string first, string second, int expected) in octants)
    {
        object coincident = Activator.CreateInstance(pointType, 240.0, 180.0)!;
        object direction = separation.Invoke(null, [coincident, coincident, first, second])!;
        double x = (double)pointType.GetProperty("X")!.GetValue(direction)!;
        double y = (double)pointType.GetProperty("Y")!.GetValue(direction)!;
        int actual = ((int)Math.Round(Math.Atan2(y, x) / (Math.PI / 4)) + 8) % 8;
        Assert(actual == expected, $"Coincident separation octant for {first}|{second} was {actual}, expected {expected}; the direction is process-dependent again.");
        Assert(Math.Abs(Math.Sqrt(x * x + y * y) - 1) < 0.000001, $"Coincident separation direction for {first}|{second} was not a unit vector.");
    }

    // Stations that are apart still separate along their own vector.
    object left = Activator.CreateInstance(pointType, 100.0, 100.0)!;
    object right = Activator.CreateInstance(pointType, 130.0, 100.0)!;
    object plain = separation.Invoke(null, [left, right, "station_a", "station_b"])!;
    Assert(Math.Abs((double)pointType.GetProperty("X")!.GetValue(plain)! - 1) < 0.000001
        && Math.Abs((double)pointType.GetProperty("Y")!.GetValue(plain)!) < 0.000001,
        "Separated stations no longer push along their own vector.");
}

static void SchematicAnnealRendersDeterministicValidSvg()
{
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-large-network.json");
    MetroLoadResult loadResult = MetroJsonLoader.LoadFromFile(samplePath);
    Assert(loadResult.IsValid && loadResult.Document is not null, "Large network sample did not load.");

    SvgRenderOptions options = new() { LayoutMode = SvgLayoutMode.SchematicAnneal };
    string first = new MetroSvgRenderer().Render(loadResult.Document!, options).Svg;
    string second = new MetroSvgRenderer().Render(loadResult.Document!, options).Svg;
    Assert(first == second, "Schematic-anneal output was not deterministic across identical renders.");

    XDocument xml = XDocument.Parse(first);
    XElement routes = xml.Descendants().First(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "routes");
    Assert((string?)routes.Attribute("data-layout") == "schematic-anneal", "Schematic-anneal did not record its layout mode.");
    AssertValidSvg(xml, "schematic-anneal SVG");
}

static void SchematicAnnealEnforcesMinimumStationSpacing()
{
    MetroExportDocument document = CreateSchematicOverlapDocument(
        new SchematicLineSpec("line_2", "Line 2", ["station_a", "station_b", "station_c"]));

    SvgRenderOptions options = CreateSchematicOverlapTestOptions(SvgLayoutMode.SchematicAnneal, minStationSpacing: 60);
    XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(document, options).Svg);

    (double X, double Y) a = GetStationCenter(xml, "station_a");
    (double X, double Y) b = GetStationCenter(xml, "station_b");
    (double X, double Y) c = GetStationCenter(xml, "station_c");
    Assert(Distance(a, b) >= 59.9, $"Schematic-anneal spacing violated between a and b: {Distance(a, b)}.");
    Assert(Distance(b, c) >= 59.9, $"Schematic-anneal spacing violated between b and c: {Distance(b, c)}.");
    Assert(Distance(a, c) >= 59.9, $"Schematic-anneal spacing violated between a and c: {Distance(a, c)}.");
    AssertValidSvg(xml, "schematic-anneal spacing SVG");
}

static void SchematicAnnealRacesStartsAndChargesPerDirectionChange()
{
    // Two properties that were each worth a measured corpus-wide improvement and
    // are easy to undo by accident.
    //
    // 1. Multi-start. The schedule is one stochastic trajectory whose outcome
    //    swings far more than its input does, so a single run is a coin flip.
    //    This fix was previously lost in an unrelated revert.
    // 2. A flat charge per direction change. The angle-only bend cost is
    //    quadratic, so two 45-degree turns cost 0.75 against 1.50 for the single
    //    90-degree turn they replace — the cost function paid a line to become a
    //    staircase. Corpus effect of the two together: mean direction changes
    //    53.4 -> 34.2 over 28 networks.
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-large-network.json");
    MetroExportDocument document = MetroJsonLoader.LoadFromFile(samplePath).Document!;
    SvgRenderOptions options = new() { LayoutMode = SvgLayoutMode.SchematicAnneal };

    SvgRenderResult result = new MetroSvgRenderer().Render(document, options);
    string audit = result.Warnings.First(w => w.StartsWith("Schematic-anneal audit: ", StringComparison.Ordinal));

    System.Text.RegularExpressions.Match starts =
        System.Text.RegularExpressions.Regex.Match(audit, @"starts (\d+) \(best #(\d+)\)");
    Assert(starts.Success, $"Schematic-anneal no longer reports its start count: {audit}");
    int startCount = int.Parse(starts.Groups[1].Value, CultureInfo.InvariantCulture);
    Assert(startCount > 1, $"A {document.Network!.Stations!.Count}-station network should race several starts, got {startCount}.");

    // The per-change charge is private, so pin it at the source: with the angle
    // term alone (quadratic, weight Bend) two 45-degree turns cost
    // 2*(0.5^2)*Bend = 0.5*Bend against 1.0*Bend for the 90-degree turn they
    // replace, so a flat per-change charge is what stops the split being cheaper.
    string metrics = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src",
        "MetroDiagram.Rendering", "MetroSvgRenderer.LayoutMetrics.cs"));
    Assert(metrics.Contains("public const double BendCount", StringComparison.Ordinal),
        "The per-direction-change charge is gone; the cost function pays lines to become staircases again.");
    Assert(metrics.Contains("changeCost", StringComparison.Ordinal),
        "BendUnitCost no longer adds the per-direction-change charge.");

    // Fixed seeds, fixed order, strict-improvement tie-break: still deterministic.
    Assert(new MetroSvgRenderer().Render(document, options).Svg == result.Svg,
        "Schematic-anneal multi-start was not deterministic across identical renders.");
}

static void SchematicAnnealAuditReportsNonIncreasingQualityCost()
{
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-large-network.json");
    MetroLoadResult loadResult = MetroJsonLoader.LoadFromFile(samplePath);
    Assert(loadResult.IsValid && loadResult.Document is not null, "Large network sample did not load.");

    SvgRenderOptions options = new() { LayoutMode = SvgLayoutMode.SchematicAnneal };
    SvgRenderResult result = new MetroSvgRenderer().Render(loadResult.Document!, options);
    string? audit = result.Warnings.FirstOrDefault(warning => warning.StartsWith("Schematic-anneal audit: quality cost ", StringComparison.Ordinal));
    Assert(audit is not null, "Schematic-anneal did not emit an audit warning.");

    string[] costs = audit!["Schematic-anneal audit: quality cost ".Length..].Split(';')[0].Split(" -> ");
    double initialCost = double.Parse(costs[0], CultureInfo.InvariantCulture);
    double finalCost = double.Parse(costs[1], CultureInfo.InvariantCulture);
    Assert(finalCost <= initialCost + 0.000001, $"Schematic-anneal increased quality cost: {initialCost} -> {finalCost}.");

    Assert(result.LayoutScore is not null, "Schematic-anneal render did not compute a layout score.");
    Assert(result.LayoutScore!.MinimumSpacingViolationCount == 0, "Schematic-anneal layout violated minimum station spacing.");
}

static void PortableSnapshotIsImmutableAndRevisionIgnoresExportTime()
{
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-small.json");
    MetroLoadResult loadResult = MetroJsonLoader.LoadFromFile(samplePath);
    Assert(loadResult.IsValid && loadResult.Document is not null, "Small sample did not load for portable snapshot test.");

    MetroExportDocument document = loadResult.Document!;
    MetroNetworkSnapshot first = MetroNetworkSnapshotAdapter.FromDocument(document);
    string originalStationName = first.Stations[0].Name;
    document.Network!.Stations![0].Name = "Mutated after capture";
    document.City!.ExportedAtUtc = "2099-01-01T00:00:00Z";
    MetroNetworkSnapshot second = MetroNetworkSnapshotAdapter.FromDocument(document);

    Assert(first.Stations[0].Name == originalStationName, "Portable snapshot changed after source DTO mutation.");
    Assert(first.Revision != second.Revision, "Station data mutation did not invalidate portable snapshot revision.");

    document.Network.Stations[0].Name = originalStationName;
    MetroNetworkSnapshot third = MetroNetworkSnapshotAdapter.FromDocument(document);
    Assert(first.Revision == third.Revision, "Export timestamp alone changed portable snapshot revision.");
}

static void PortableSnapshotJsonPreservesExporterSchema()
{
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-pathpoints.json");
    MetroLoadResult source = MetroJsonLoader.LoadFromFile(samplePath);
    Assert(source.IsValid && source.Document is not null, "Path-point sample did not load for portable JSON test.");

    MetroNetworkSnapshot snapshot = MetroNetworkSnapshotAdapter.FromDocument(source.Document!);
    string json = MetroSnapshotJsonWriter.Write(snapshot, "CS2 Metro Diagram Real Exporter", "test-version", "unknown");
    MetroLoadResult roundTrip = MetroJsonLoader.LoadFromJson(json);
    Assert(roundTrip.IsValid && roundTrip.Document is not null, "Portable snapshot JSON did not round-trip through the existing loader.");
    Assert(roundTrip.Document!.City!.Name == source.Document!.City!.Name, "Portable snapshot JSON changed city name.");
    Assert(roundTrip.Document.Network!.Stations!.Count == source.Document.Network!.Stations!.Count, "Portable snapshot JSON changed station count.");
    Assert(roundTrip.Document.Network.Lines!.Count == source.Document.Network.Lines!.Count, "Portable snapshot JSON changed line count.");
    Assert(roundTrip.Document.Network.Lines[0].PathPoints!.Count == source.Document.Network.Lines[0].PathPoints!.Count, "Portable snapshot JSON changed path-point count.");

    using JsonDocument parsed = JsonDocument.Parse(json);
    JsonElement root = parsed.RootElement;
    Assert(root.GetProperty("schemaVersion").GetInt32() == 1, "Portable snapshot JSON changed schemaVersion.");
    Assert(root.GetProperty("generator").GetProperty("version").GetString() == "test-version", "Portable snapshot JSON changed generator version.");
}

static void PortableGeographicRendererMatchesDesktopRouteSemantics()
{
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-small.json");
    MetroLoadResult loadResult = MetroJsonLoader.LoadFromFile(samplePath);
    Assert(loadResult.IsValid && loadResult.Document is not null, "Small sample did not load for portable geographic parity test.");

    MetroExportDocument document = loadResult.Document!;
    XDocument desktop = XDocument.Parse(new MetroSvgRenderer().Render(document, new SvgRenderOptions
    {
        LayoutMode = SvgLayoutMode.Geographic,
        UsePathPoints = true
    }).Svg);
    PortableRenderResult portableResult = new PortableMetroSvgRenderer().Render(
        MetroNetworkSnapshotAdapter.FromDocument(document),
        new PortableRenderOptions { LayoutMode = PortableLayoutMode.Geographic });
    XDocument portable = XDocument.Parse(portableResult.Svg);

    int desktopRoutes = desktop.Descendants().Count(element => (string?)element.Attribute("class") == "route");
    int portableRoutes = portable.Descendants().Count(element => (string?)element.Attribute("class") == "route");
    Assert(desktopRoutes == portableRoutes, $"Desktop/runtime route counts differed: {desktopRoutes} vs {portableRoutes}.");
    Assert(portableRoutes == 1, "Portable geographic sample did not render its route.");
    Assert(portable.Descendants().Count(element => (string?)element.Attribute("class") == "station") == 4, "Portable geographic sample did not preserve station semantics.");
    AssertValidSvg(portable, "portable geographic SVG");
}

static void PortableSchematicAnnealIsDeterministicValidXml()
{
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-large-network.json");
    MetroLoadResult loadResult = MetroJsonLoader.LoadFromFile(samplePath);
    Assert(loadResult.IsValid && loadResult.Document is not null, "Large sample did not load for portable anneal test.");
    MetroNetworkSnapshot snapshot = MetroNetworkSnapshotAdapter.FromDocument(loadResult.Document!);
    PortableRenderOptions options = new PortableRenderOptions { LayoutMode = PortableLayoutMode.SchematicAnneal };

    string first = new PortableMetroSvgRenderer().Render(snapshot, options).Svg;
    string second = new PortableMetroSvgRenderer().Render(snapshot, options).Svg;
    Assert(first == second, "Portable schematic-anneal output was not deterministic.");
    XDocument xml = XDocument.Parse(first);
    Assert((string?)xml.Root!.Attribute("data-layout") == "schematic-anneal", "Portable renderer did not record schematic-anneal layout.");
    Assert((string?)xml.Root.Attribute("data-snapshot-revision") == snapshot.Revision, "Portable renderer did not record snapshot revision.");
    AssertValidSvg(xml, "portable schematic-anneal SVG");
}

static void PortableSchematicCollapsesMirroredOutAndBackRouteChains()
{
    string[] rawStops = ["a", "b", "c", "d", "e", "d", "c", "b"];
    MetroNetworkSnapshot snapshot = new(
        "Mirror City",
        "2026-07-15T00:00:00Z",
        [
            new MetroSnapshotStation("a", "Alpha", 0, 0, ["line_1"], false),
            new MetroSnapshotStation("b", "Bravo", 100, 10, ["line_1"], false),
            new MetroSnapshotStation("c", "Central", 200, 20, ["line_1"], false),
            new MetroSnapshotStation("d", "Delta", 300, 30, ["line_1"], false),
            new MetroSnapshotStation("e", "Echo", 400, 40, ["line_1"], false)
        ],
        [new MetroSnapshotLine("line_1", "Line 1", "#1565C0", "metro", rawStops, [])]);

    XDocument xml = XDocument.Parse(new PortableMetroSvgRenderer().Render(
        snapshot,
        new PortableRenderOptions { LayoutMode = PortableLayoutMode.SchematicAnneal }).Svg);
    XElement route = xml.Descendants().Single(element => (string?)element.Attribute("class") == "route");
    string[] renderedPoints = route.RouteLayoutPoints()
        .Split(' ', StringSplitOptions.RemoveEmptyEntries);

    Assert((string?)route.Attribute("data-route-chain-normalized") == "true", "Portable renderer did not report out-and-back normalization.");
    Assert((string?)route.Attribute("data-raw-stop-count") == "8", "Portable renderer changed the recorded raw stop count.");
    Assert((string?)route.Attribute("data-render-stop-count") == "5", "Portable renderer did not collapse the mirrored return leg.");
    Assert(renderedPoints.Length == 5, $"Portable route still rendered {renderedPoints.Length} mirrored points instead of 5.");
    Assert(rawStops.Length == 8, "Portable route normalization mutated the source stop sequence.");
    AssertValidSvg(xml, "portable mirrored out-and-back SVG");
}

static void PortableLabelsUseCollisionAwareCandidatePositions()
{
    MetroNetworkSnapshot snapshot = new(
        "Label City",
        "2026-07-15T00:00:00Z",
        [
            new MetroSnapshotStation("a", "第一中央换乘车站", 0, 0, ["line_1", "line_2"], true),
            new MetroSnapshotStation("b", "第二中央换乘车站", 100, 0, ["line_1", "line_2"], true),
            new MetroSnapshotStation("c", "第三中央换乘车站", 200, 0, ["line_1", "line_2"], true),
            new MetroSnapshotStation("d", "第四中央换乘车站", 300, 0, ["line_1", "line_2"], true)
        ],
        [
            new MetroSnapshotLine("line_1", "Line 1", "#1565C0", "metro", ["a", "b", "c", "d"], []),
            new MetroSnapshotLine("line_2", "Line 2", "#D32F2F", "metro", ["a", "b", "c", "d"], [])
        ]);
    PortableRenderOptions options = new PortableRenderOptions
    {
        LayoutMode = PortableLayoutMode.SchematicAnneal,
        Width = 900,
        Height = 500,
        LegendWidth = 150,
        LabelFontSize = 14,
        HideCrowdedLabels = true
    };

    XDocument xml = XDocument.Parse(new PortableMetroSvgRenderer().Render(snapshot, options).Svg);
    List<XElement> labels = xml.Descendants()
        .Where(element => (string?)element.Attribute("class") == "station-label")
        .ToList();
    Assert(labels.Count == 4, "Protected interchange labels were unexpectedly hidden.");
    string[] positions = labels
        .Select(element => (string?)element.Attribute("data-label-position") ?? string.Empty)
        .ToArray();
    string[] candidates =
    [
        "right", "left", "top", "bottom", "top-right", "bottom-right", "top-left", "bottom-left",
        "right-far", "left-far", "top-far", "bottom-far", "top-right-far", "bottom-right-far", "top-left-far", "bottom-left-far"
    ];
    Assert(positions.All(position => candidates.Contains(position, StringComparer.Ordinal)), "Portable labels emitted an unknown candidate position.");
    Assert(positions.Any(position => !string.Equals(position, "right", StringComparison.Ordinal)),
        $"Portable labels still used the legacy fixed right-side placement: {string.Join(", ", positions)}.");
    AssertNamesAreReadable(xml, "portable labels");
    AssertValidSvg(xml, "portable collision-aware label SVG");
}

static void PortableSchematicAnnealHandlesTwoHundredStationsWithinBudget()
{
    List<MetroSnapshotStation> stations = new();
    List<string> stops = new();
    for (int i = 0; i < 200; i++)
    {
        string id = $"station_{i}";
        stops.Add(id);
        stations.Add(new MetroSnapshotStation(id, $"Station {i + 1}", i * 50, Math.Sin(i * 0.22) * 300, ["line_1"], false));
    }

    MetroNetworkSnapshot snapshot = new(
        "Performance City",
        "2026-07-13T00:00:00Z",
        stations,
        [new MetroSnapshotLine("line_1", "Line 1", "#1565C0", "metro", stops, [])]);
    PortableRenderResult result = new PortableMetroSvgRenderer().Render(
        snapshot,
        new PortableRenderOptions { LayoutMode = PortableLayoutMode.SchematicAnneal, AnnealAttemptLimit = 6000 });

    Assert(result.ElapsedMilliseconds < 5000, $"Portable 200-station render exceeded 5 s budget: {result.ElapsedMilliseconds} ms.");
    Assert(result.StationCount == 200, $"Portable 200-station render reported {result.StationCount} stations.");
    AssertValidSvg(XDocument.Parse(result.Svg), "portable 200-station SVG");
}

static void PortableEmptySnapshotExportsAndRendersSafely()
{
    MetroNetworkSnapshot snapshot = MetroNetworkSnapshot.Empty("2026-07-13T00:00:00Z");
    string json = MetroSnapshotJsonWriter.Write(snapshot, "CS2 Metro Diagram Real Exporter", "test-version", "unknown");
    MetroLoadResult roundTrip = MetroJsonLoader.LoadFromJson(json);

    Assert(roundTrip.IsValid && roundTrip.Document is not null, "Empty portable snapshot JSON did not load.");
    Assert(roundTrip.Document!.Network!.Stations!.Count == 0, "Empty portable snapshot JSON created stations.");
    Assert(roundTrip.Document.Network.Lines!.Count == 0, "Empty portable snapshot JSON created lines.");

    foreach (PortableLayoutMode layoutMode in new[] { PortableLayoutMode.Geographic, PortableLayoutMode.SchematicAnneal })
    {
        PortableRenderResult result = new PortableMetroSvgRenderer().Render(
            snapshot,
            new PortableRenderOptions { LayoutMode = layoutMode });
        Assert(result.StationCount == 0 && result.LineCount == 0, $"Empty {layoutMode} render reported network content.");
        AssertValidSvg(XDocument.Parse(result.Svg), $"portable empty {layoutMode} SVG");
    }
}

static void InGamePreviewRenderProfilesKeepStableDefaults()
{
    PortableRenderOptions schematic = PortableRenderProfiles.CreateInGameSchematic(false, true);
    Assert(schematic.LayoutMode == PortableLayoutMode.SchematicAnneal, "In-game schematic profile selected the wrong layout.");
    Assert(schematic.Width == 1800 && schematic.Height == 1100, "In-game schematic profile dimensions changed unexpectedly.");
    Assert(!schematic.AdaptCanvasHeightToNetwork, "In-game schematic profile re-enabled per-network canvas dimensions.");
    Assert(schematic.MergeServiceFamilies, "In-game schematic profile stopped merging service families.");
    Assert(schematic.SnapToOctilinearGrid, "In-game schematic profile did not enable the candidate octilinear pass.");
    Assert(!schematic.ShowGenericStationNames && schematic.HideCrowdedLabels, "In-game schematic profile label defaults changed unexpectedly.");

    PortableRenderOptions geographic = PortableRenderProfiles.CreateInGameGeographic(true, false);
    Assert(geographic.LayoutMode == PortableLayoutMode.Geographic, "In-game geographic profile selected the wrong layout.");
    Assert(geographic.Width == schematic.Width && geographic.Height == schematic.Height, "In-game layouts no longer share one viewport size.");
    Assert(!geographic.AdaptCanvasHeightToNetwork, "In-game geographic profile re-enabled per-network canvas dimensions.");
    Assert(!geographic.SnapToOctilinearGrid, "In-game geographic profile inherited schematic octilinear snapping.");
    Assert(geographic.ShowGenericStationNames && !geographic.HideCrowdedLabels, "In-game geographic profile did not preserve requested label options.");
}

static void PortableRendererEmitsCjkCapableFontFallbacks()
{
    MetroLoadResult loadResult = MetroJsonLoader.LoadFromFile(Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-small.json"));
    Assert(loadResult.IsValid && loadResult.Document is not null, "Small sample did not load for portable font fallback test.");

    MetroNetworkSnapshot snapshot = MetroNetworkSnapshotAdapter.FromDocument(loadResult.Document!);
    string svg = new PortableMetroSvgRenderer().Render(
        snapshot,
        PortableRenderProfiles.CreateInGameGeographic(false, true)).Svg;

    Assert(svg.Contains("Noto Sans SC", StringComparison.Ordinal), "Portable SVG no longer includes the Simplified Chinese font fallback used by CS2.");
    Assert(svg.Contains("Noto Sans TC", StringComparison.Ordinal), "Portable SVG no longer includes the Traditional Chinese font fallback used by CS2.");
    AssertValidSvg(XDocument.Parse(svg), "portable CJK font fallback SVG");
}

static void PortableRendererKeepsStationsAndLabelsInsideMapFrame()
{
    MetroLoadResult loadResult = MetroJsonLoader.LoadFromFile(Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-small.json"));
    Assert(loadResult.IsValid && loadResult.Document is not null, "Small sample did not load for portable map-frame test.");
    MetroNetworkSnapshot snapshot = MetroNetworkSnapshotAdapter.FromDocument(loadResult.Document!);

    foreach (PortableLayoutMode layoutMode in new[] { PortableLayoutMode.Geographic, PortableLayoutMode.SchematicAnneal })
    {
        PortableRenderOptions options = new()
        {
            LayoutMode = layoutMode,
            Width = 720,
            Height = 480,
            Padding = 24,
            LegendWidth = 120,
            RouteWidth = 12,
            StationRadius = 10,
            LabelFontSize = 16,
            ShowGenericStationNames = true,
            HideCrowdedLabels = false
        };
        XDocument xml = XDocument.Parse(new PortableMetroSvgRenderer().Render(snapshot, options).Svg);
        double safetyInset = Math.Max(options.StationRadius * 1.55 + 3, options.RouteWidth / 2 + 3);
        double left = options.Padding + safetyInset;
        double right = options.Width - options.Padding - options.LegendWidth - safetyInset;
        double top = options.Padding + 60 + safetyInset;
        double bottom = options.Height - options.Padding - safetyInset;

        foreach (XElement station in xml.Descendants().Where(element => (string?)element.Attribute("class") == "station"))
        {
            double cx = ReadDouble(station.Attribute("cx"));
            double cy = ReadDouble(station.Attribute("cy"));
            double radius = ReadDouble(station.Attribute("r"));
            Assert(cx - radius >= options.Padding - 0.001 && cx + radius <= options.Width - options.Padding - options.LegendWidth + 0.001,
                $"Portable {layoutMode} station marker escaped the horizontal map frame.");
            Assert(cy - radius >= options.Padding + 60 - 0.001 && cy + radius <= options.Height - options.Padding + 0.001,
                $"Portable {layoutMode} station marker escaped the vertical map frame.");
        }

        foreach (XElement label in xml.Descendants().Where(element => (string?)element.Attribute("class") == "station-label"))
        {
            double x = ReadDouble(label.Attribute("x"));
            double y = ReadDouble(label.Attribute("y"));
            double estimatedWidth = Math.Max(label.Value.Length, 2) * options.LabelFontSize * 0.72;
            string anchor = (string?)label.Attribute("text-anchor") ?? "start";
            double boxLeft = anchor == "middle" ? x - (estimatedWidth / 2) : anchor == "end" ? x - estimatedWidth : x;
            Assert(boxLeft >= left - 0.001 && boxLeft + estimatedWidth <= right + 0.001,
                $"Portable {layoutMode} station label escaped the horizontal safe frame.");
            Assert(y - options.LabelFontSize >= top - 0.001 && y + 4 <= bottom + 0.001,
                $"Portable {layoutMode} station label escaped the vertical safe frame.");
        }
    }
}

static void PortableSchematicKeepsSingleFamilyNetworksOnStablePreviewCanvas()
{
    List<MetroSnapshotStation> stations = new();
    List<string> stops = new();
    for (int i = 0; i < 7; i++)
    {
        string id = $"station_{i + 1}";
        stops.Add(id);
        stations.Add(new MetroSnapshotStation(
            id,
            $"Named stop {i + 1}",
            100 + (i * 0.02),
            i * 900,
            ["line_1"],
            false));
    }

    MetroNetworkSnapshot snapshot = new(
        "Single Line City",
        "2026-07-16T00:00:00Z",
        stations,
        [new MetroSnapshotLine("line_1", "Line 1", "#45c52d", "metro", stops, [])]);
    PortableRenderOptions options = PortableRenderProfiles.CreateInGameSchematic(true, false);
    XDocument xml = XDocument.Parse(new PortableMetroSvgRenderer().Render(snapshot, options).Svg);
    XElement root = xml.Root ?? throw new InvalidOperationException("Single-family portable SVG has no root element.");

    Assert(ReadDouble(root.Attribute("width")) == options.Width, "Single-family schematic changed the stable preview width.");
    Assert(ReadDouble(root.Attribute("height")) == options.Height,
        $"Single-family schematic inherited an extreme geographic aspect ratio: {root.Attribute("height")?.Value}.");
    Assert((string?)root.Attribute("viewBox") == $"0 0 {options.Width} {options.Height}", "Single-family schematic viewBox no longer matches the stable preview canvas.");
    Assert((string?)root.Attribute("overflow") == "hidden", "Portable SVG no longer contains the overflow safety boundary.");

    XElement route = xml.Descendants().Single(element => (string?)element.Attribute("class") == "route");
    List<(double X, double Y)> routePoints = SplitPoints(route.RouteLayoutPoints()).ToList();
    Assert(routePoints.Count == stops.Count, "Single-family schematic lost route stations.");
    Assert(routePoints.All(point => point.X >= 0 && point.X <= options.Width && point.Y >= 0 && point.Y <= options.Height),
        "Single-family schematic route escaped the SVG canvas.");
    AssertValidSvg(xml, "portable single-family stable-canvas SVG");
}

static void InGamePreviewProfilesContainExtremeAspectNetworks()
{
    MetroNetworkSnapshot[] cases =
    [
        BuildPortableStressSnapshot("Horizontal", [(0d, 100d), (1000d, 100.02d), (2500d, 100.04d), (6000d, 100.06d)]),
        BuildPortableStressSnapshot("Vertical", [(100d, 0d), (100.02d, 1000d), (100.04d, 2500d), (100.06d, 6000d)]),
        BuildPortableStressSnapshot("Diagonal", [(0d, 0d), (1000d, 1000d), (2500d, 2500d), (6000d, 6000d)]),
        BuildPortableParallelVerticalStressSnapshot(),
        BuildPortableCrossingStressSnapshot(),
        BuildPortableStressSnapshot("Large Coordinates", [(-900000d, -700000d), (-300000d, -200000d), (400000d, 300000d), (950000d, 850000d)])
    ];

    foreach (MetroNetworkSnapshot snapshot in cases)
    {
        foreach (PortableRenderOptions options in new[]
        {
            PortableRenderProfiles.CreateInGameSchematic(true, false),
            PortableRenderProfiles.CreateInGameGeographic(true, false)
        })
        {
            XDocument xml = XDocument.Parse(new PortableMetroSvgRenderer().Render(snapshot, options).Svg);
            XElement root = xml.Root ?? throw new InvalidOperationException($"{snapshot.CityName} portable SVG has no root element.");
            Assert(ReadDouble(root.Attribute("width")) == options.Width && ReadDouble(root.Attribute("height")) == options.Height,
                $"{snapshot.CityName} {options.LayoutMode} changed the fixed in-game canvas.");
            Assert((string?)root.Attribute("viewBox") == $"0 0 {options.Width} {options.Height}",
                $"{snapshot.CityName} {options.LayoutMode} emitted a mismatched viewBox.");

            foreach (XElement route in xml.Descendants().Where(element => (string?)element.Attribute("class") == "route"))
            {
                Assert(SplitPoints((string?)route.RouteGeometryPoints()).All(point =>
                        point.X >= -0.001 && point.X <= options.Width + 0.001
                        && point.Y >= -0.001 && point.Y <= options.Height + 0.001),
                    $"{snapshot.CityName} {options.LayoutMode} route escaped the in-game canvas.");
            }

            foreach (XElement station in xml.Descendants().Where(element => (string?)element.Attribute("class") == "station"))
            {
                double cx = ReadDouble(station.Attribute("cx"));
                double cy = ReadDouble(station.Attribute("cy"));
                double radius = ReadDouble(station.Attribute("r"));
                Assert(cx - radius >= -0.001 && cx + radius <= options.Width + 0.001
                    && cy - radius >= -0.001 && cy + radius <= options.Height + 0.001,
                    $"{snapshot.CityName} {options.LayoutMode} station marker escaped the in-game canvas.");
            }

            foreach (XElement label in xml.Descendants().Where(element => (string?)element.Attribute("class") == "station-label"))
            {
                double x = ReadDouble(label.Attribute("x"));
                double y = ReadDouble(label.Attribute("y"));
                Assert(x >= -0.001 && x <= options.Width + 0.001 && y >= -0.001 && y <= options.Height + 0.001,
                    $"{snapshot.CityName} {options.LayoutMode} station label anchor escaped the in-game canvas.");
            }

            AssertValidSvg(xml, $"{snapshot.CityName} {options.LayoutMode} stress SVG");
        }
    }
}

static MetroNetworkSnapshot BuildPortableStressSnapshot(string name, IReadOnlyList<(double X, double Z)> coordinates)
{
    List<MetroSnapshotStation> stations = new();
    List<string> stops = new();
    for (int i = 0; i < coordinates.Count; i++)
    {
        string id = $"{name}_{i}";
        stops.Add(id);
        stations.Add(new MetroSnapshotStation(id, $"{name} Station {i + 1}", coordinates[i].X, coordinates[i].Z, ["line_1"], false));
    }

    return new MetroNetworkSnapshot(name + " City", "2026-07-16T00:00:00Z", stations,
        [new MetroSnapshotLine("line_1", "Line 1", "#45c52d", "metro", stops, [])]);
}

static MetroNetworkSnapshot BuildPortableParallelVerticalStressSnapshot()
{
    List<MetroSnapshotStation> stations = new();
    List<string> line1 = new();
    List<string> line2 = new();
    for (int i = 0; i < 5; i++)
    {
        string first = $"parallel_a_{i}";
        string second = $"parallel_b_{i}";
        line1.Add(first);
        line2.Add(second);
        stations.Add(new MetroSnapshotStation(first, $"West {i + 1}", 100, i * 1500, ["line_1"], false));
        stations.Add(new MetroSnapshotStation(second, $"East {i + 1}", 112, i * 1500, ["line_2"], false));
    }

    return new MetroNetworkSnapshot("Parallel Vertical City", "2026-07-16T00:00:00Z", stations,
    [
        new MetroSnapshotLine("line_1", "Line 1", "#45c52d", "metro", line1, []),
        new MetroSnapshotLine("line_2", "Line 2", "#315fbd", "metro", line2, [])
    ]);
}

static MetroNetworkSnapshot BuildPortableCrossingStressSnapshot()
{
    List<MetroSnapshotStation> stations =
    [
        new MetroSnapshotStation("west", "West", -4000, 0, ["line_1"], false),
        new MetroSnapshotStation("center", "Central Interchange", 0, 0, ["line_1", "line_2"], true),
        new MetroSnapshotStation("east", "East", 4000, 0, ["line_1"], false),
        new MetroSnapshotStation("north", "North", 0, 7000, ["line_2"], false),
        new MetroSnapshotStation("south", "South", 0, -7000, ["line_2"], false)
    ];
    return new MetroNetworkSnapshot("Crossing City", "2026-07-16T00:00:00Z", stations,
    [
        new MetroSnapshotLine("line_1", "Line 1", "#45c52d", "metro", ["west", "center", "east"], []),
        new MetroSnapshotLine("line_2", "Line 2", "#315fbd", "metro", ["north", "center", "south"], [])
    ]);
}

static void SvgSnapshotWriterKeepsLatestStableAndSnapshotsUnique()
{
    string root = Path.Combine(FindRepositoryRoot(), "artifacts", "test-temp", "svg-snapshot-" + Guid.NewGuid().ToString("N"));
    DateTime timestamp = new(2026, 7, 13, 14, 25, 30, DateTimeKind.Local);
    const string svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"><title>Preview</title></svg>";

    try
    {
        SvgSnapshotWriteResult first = SvgSnapshotFileWriter.Write(root, "Test: City", svg, timestamp);
        SvgSnapshotWriteResult second = SvgSnapshotFileWriter.Write(root, "Test: City", svg, timestamp);

        Assert(first.LatestPath == second.LatestPath, "Repeated SVG saves changed the stable latest path.");
        Assert(Path.GetFileName(first.LatestPath) == SvgSnapshotFileWriter.LatestFileName, "SVG latest filename changed unexpectedly.");
        Assert(Path.GetDirectoryName(first.SnapshotPath) == Path.Combine(root, "exports"), "SVG snapshot was not written under exports.");
        Assert(first.SnapshotPath != second.SnapshotPath, "Repeated same-second SVG saves overwrote a snapshot.");
        Assert(Path.GetFileName(first.SnapshotPath).Contains("Test-City-20260713-142530", StringComparison.Ordinal), "SVG snapshot filename did not contain the sanitized city and shared timestamp.");
        Assert(File.ReadAllText(first.LatestPath) == svg, "SVG latest content changed during write.");
        Assert(File.ReadAllText(first.SnapshotPath) == svg && File.ReadAllText(second.SnapshotPath) == svg, "SVG snapshot content changed during write.");
    }
    finally
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, true);
        }
    }
}

static void InGamePreviewUiAvoidsUnsupportedMixedUnitCalc()
{
    string scriptPath = Path.Combine(FindRepositoryRoot(), "CS2 Metro", "CS2 Metro.mjs");
    string script = File.ReadAllText(scriptPath);

    Assert(
        !script.Contains("calc(100%", StringComparison.OrdinalIgnoreCase),
        "In-game preview UI reintroduced percentage/rem calc(), which CS2 Coherent UI cannot resolve.");
    Assert(
        script.Contains("dangerouslySetInnerHTML", StringComparison.Ordinal),
        "In-game preview UI no longer mounts renderer-owned SVG inline.");
}

static void InGamePreviewDefaultsToGeographicAndInheritsGameFont()
{
    string repositoryRoot = FindRepositoryRoot();
    string script = File.ReadAllText(Path.Combine(repositoryRoot, "CS2 Metro", "CS2 Metro.mjs"));
    string setting = File.ReadAllText(Path.Combine(repositoryRoot, "CS2 Metro", "Setting.cs"));
    string controller = File.ReadAllText(Path.Combine(repositoryRoot, "CS2 Metro", "InGamePreviewUISystem.cs"));

    Assert(script.Contains("layout: \"geographic\"", StringComparison.Ordinal), "In-game preview JavaScript fallback layout is no longer geographic.");
    Assert(script.Contains("font-family:var(--fontFamily)", StringComparison.Ordinal), "Inline SVG no longer inherits the CS2 locale-aware font family.");
    Assert(script.Contains("replace(/\\sfont-family", StringComparison.Ordinal), "Inline SVG no longer removes renderer hard-coded font attributes before mounting.");
    Assert(setting.Contains("InGamePreviewLayout { get; set; } = PreviewLayoutGeographic", StringComparison.Ordinal), "New preview settings no longer default to geographic.");
    Assert(setting.Contains("InGamePreviewGeographicDefaultApplied", StringComparison.Ordinal), "Preview settings no longer contain the one-time geographic default migration marker.");
    Assert(controller.Contains("Applied the geographic in-game preview default migration", StringComparison.Ordinal), "Existing preview settings are no longer migrated to the geographic default once.");
}

static void InGamePreviewHonorsModInterfaceLanguageOverride()
{
    string repositoryRoot = FindRepositoryRoot();
    string script = File.ReadAllText(Path.Combine(repositoryRoot, "CS2 Metro", "CS2 Metro.mjs"));
    string controller = File.ReadAllText(Path.Combine(repositoryRoot, "CS2 Metro", "InGamePreviewUISystem.cs"));

    Assert(script.Contains("state.interfaceLanguage === \"en\"", StringComparison.Ordinal), "Preview UI no longer applies the explicit English override.");
    Assert(script.Contains("state.interfaceLanguage === \"zh-HANS\"", StringComparison.Ordinal), "Preview UI no longer applies the explicit Simplified Chinese override.");
    Assert(controller.Contains("\"interfaceLanguage\"", StringComparison.Ordinal), "Preview controller no longer publishes the mod interface language.");
}

static void InGamePreviewUsesGameStyleButtonsAndToggles()
{
    string script = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "CS2 Metro", "CS2 Metro.mjs"));

    Assert(!script.Contains("type: \"checkbox\"", StringComparison.Ordinal), "In-game preview reintroduced a native checkbox that Coherent renders as an input box.");
    Assert(script.Contains("variant: selected === true ? \"primary\" : \"flat\"", StringComparison.Ordinal), "Preview command buttons no longer use CS2 flat/primary variants.");
    Assert(script.Contains("variant: checked === true ? \"primary\" : \"flat\"", StringComparison.Ordinal), "Preview filter toggles no longer use CS2 flat/primary variants.");
    Assert(script.Contains("\"aria-pressed\": checked === true", StringComparison.Ordinal), "Preview filter toggles no longer publish their pressed state.");
    Assert(script.Contains("onClick: () => onChange(checked !== true)", StringComparison.Ordinal), "Preview filter toggles no longer change state from the complete control surface.");
}

static void InGamePreviewUsesCoherentCompatibleMouseDragging()
{
    string script = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "CS2 Metro", "CS2 Metro.mjs"));

    Assert(script.Contains("onMouseDown", StringComparison.Ordinal), "Preview map no longer starts dragging from a Coherent-compatible mouse event.");
    Assert(script.Contains("window.addEventListener(\"mousemove\"", StringComparison.Ordinal), "Preview map no longer tracks drag movement outside the viewport.");
    Assert(script.Contains("window.addEventListener(\"mouseup\"", StringComparison.Ordinal), "Preview map no longer ends a drag through the global mouse release event.");
    Assert(!script.Contains("setPointerCapture", StringComparison.Ordinal), "Preview map still depends on pointer capture, which is unreliable in CS2 Coherent UI.");
}

static void InGamePreviewZoomsThroughSvgViewBox()
{
    string script = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "CS2 Metro", "CS2 Metro.mjs"));

    Assert(script.Contains("function parseSvgViewBox", StringComparison.Ordinal), "Preview UI no longer reads the renderer-owned SVG viewBox.");
    Assert(script.Contains("svgElement.setAttribute(\"viewBox\"", StringComparison.Ordinal), "Preview zoom no longer updates the SVG viewBox for vector rerendering.");
    Assert(script.Contains("pixelsPerUnit", StringComparison.Ordinal), "Preview drag no longer converts screen movement into SVG coordinates.");
    Assert(!script.Contains("transform: `translate(${offset.x}px, ${offset.y}px) scale(${scale})`", StringComparison.Ordinal),
        "Preview zoom reintroduced CSS texture scaling, which blurs enlarged SVG text in CS2.");
    Assert(script.Contains("text-rendering=\"geometricPrecision\"", StringComparison.Ordinal), "Inline preview SVG no longer requests precise text rendering.");
}

static void InGamePreviewWheelZoomAnchorsToCursor()
{
    string script = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "CS2 Metro", "CS2 Metro.mjs"));

    Assert(script.Contains("export function computeCursorAnchoredPan", StringComparison.Ordinal),
        "Cursor-anchored zoom math is no longer an exported, testable pure function.");
    Assert(script.Contains("zoomAt(event.deltaY < 0 ? 1.12 : 0.89, event.clientX, event.clientY)", StringComparison.Ordinal),
        "Wheel zoom no longer anchors to the cursor position.");
    Assert(script.Contains("getBoundingClientRect()", StringComparison.Ordinal),
        "Cursor-anchored zoom no longer measures the host box for screen-to-SVG conversion.");
}

static void PortableRendererLocalizesSheetTitleAndLegendHeader()
{
    MetroNetworkSnapshot snapshot = new(
        "测试城",
        "2026-07-17T00:00:00Z",
        [
            new MetroSnapshotStation("a", "一号站", 0, 0, ["line_1"], false),
            new MetroSnapshotStation("b", "二号站", 100, 0, ["line_1"], false)
        ],
        [new MetroSnapshotLine("line_1", "1号线", "#1565C0", "metro", ["a", "b"], [])]);

    PortableMetroSvgRenderer renderer = new();
    string defaults = renderer.Render(snapshot, new PortableRenderOptions { LayoutMode = PortableLayoutMode.Geographic }).Svg;
    Assert(defaults.Contains("测试城 Metro Diagram", StringComparison.Ordinal), "Default sheet title format changed.");
    Assert(defaults.Contains(">Lines</text>", StringComparison.Ordinal), "Default legend header changed.");

    string localized = renderer.Render(snapshot, new PortableRenderOptions
    {
        LayoutMode = PortableLayoutMode.Geographic,
        TitleSuffix = "地铁线路图",
        LegendHeader = "线路"
    }).Svg;
    Assert(localized.Contains("测试城地铁线路图", StringComparison.Ordinal), "Chinese sheet title was not applied.");
    Assert(localized.Contains(">线路</text>", StringComparison.Ordinal), "Chinese legend header was not applied.");
    Assert(!localized.Contains("Metro Diagram", StringComparison.Ordinal), "Localized sheet still contains the English title.");
    AssertValidSvg(XDocument.Parse(localized), "localized portable sheet SVG");
}

static void PortableAnnealSpendsLeftoverBudgetOnRestarts()
{
    // Small networks leave most of the attempt budget unused; extra starts
    // spend it. Both real validation cities compute one start, so their
    // outputs stay byte-identical to the single-start behavior.
    Assert(PortableMetroSvgRenderer.ComputeAnnealStartCount(22, 24000) == 3, "A 22-station network should run three anneal starts.");
    Assert(PortableMetroSvgRenderer.ComputeAnnealStartCount(4, 24000) == 3, "A tiny network should clamp to three anneal starts.");
    Assert(PortableMetroSvgRenderer.ComputeAnnealStartCount(40, 24000) == 2, "A 40-station network should run two anneal starts.");
    Assert(PortableMetroSvgRenderer.ComputeAnnealStartCount(59, 24000) == 1, "The 59-station validation city must keep a single start.");
    Assert(PortableMetroSvgRenderer.ComputeAnnealStartCount(51, 24000) == 1, "The 51-station validation city must keep a single start.");
    Assert(PortableMetroSvgRenderer.ComputeAnnealStartCount(200, 24000) == 1, "Budget-saturated networks must keep a single start.");
    Assert(PortableMetroSvgRenderer.ComputeAnnealStartCount(22, 6000) == 1, "Callers with a capped attempt budget must keep a single start.");
}

static void PortableRendererHidesBracketedDefaultAssetNames()
{
    MetroNetworkSnapshot snapshot = new(
        "Bracket City",
        "2026-07-17T00:00:00Z",
        [
            new MetroSnapshotStation("a", "高架地铁站（小型）", 0, 0, ["line_1"], false),
            new MetroSnapshotStation("b", "中央站（东）", 100, 0, ["line_1"], false),
            new MetroSnapshotStation("c", "地铁站（高架旁路）", 200, 0, ["line_1"], false)
        ],
        [new MetroSnapshotLine("line_1", "Line 1", "#1565C0", "metro", ["a", "b", "c"], [])]);

    PortableMetroSvgRenderer renderer = new();
    XDocument hidden = XDocument.Parse(renderer.Render(snapshot, new PortableRenderOptions
    {
        LayoutMode = PortableLayoutMode.Geographic,
        ShowGenericStationNames = false
    }).Svg);
    string[] hiddenLabels = hidden.Descendants()
        .Where(element => (string?)element.Attribute("class") == "station-label")
        .Select(element => element.Value)
        .ToArray();
    Assert(hiddenLabels.SequenceEqual(["中央站（东）"]),
        $"Bracketed default asset names were not hidden: {string.Join(", ", hiddenLabels)}.");

    XDocument shown = XDocument.Parse(renderer.Render(snapshot, new PortableRenderOptions
    {
        LayoutMode = PortableLayoutMode.Geographic,
        ShowGenericStationNames = true
    }).Svg);
    int shownCount = shown.Descendants().Count(element => (string?)element.Attribute("class") == "station-label");
    Assert(shownCount == 3, "Show-generic mode no longer restores the default asset names.");
}

static void SameNameDifferentColorLinesStaySeparateRoutes()
{
    // Regression for issue #4: six auto-named "地铁路线工具" lines with distinct
    // colors were merged into one display family, so 8 exported lines rendered
    // as 3. Same name + same color must still merge (service variants).
    MetroNetworkSnapshot snapshot = new(
        "Family City",
        "2026-07-18T00:00:00Z",
        [
            new MetroSnapshotStation("a", "甲站", 0, 0, ["tool_1", "tool_2", "tool_3", "named_1", "named_1x"], true),
            new MetroSnapshotStation("b", "乙站", 100, 0, ["tool_1", "named_1", "named_1x"], false),
            new MetroSnapshotStation("c", "丙站", 100, 100, ["tool_2"], false),
            new MetroSnapshotStation("d", "丁站", 0, 100, ["tool_3", "named_1x"], false)
        ],
        [
            new MetroSnapshotLine("tool_1", "地铁路线工具", "#29DB8E", "metro", ["a", "b"], []),
            new MetroSnapshotLine("tool_2", "地铁路线工具", "#B6C023", "metro", ["a", "c"], []),
            new MetroSnapshotLine("tool_3", "地铁路线工具", "#236AC0", "metro", ["a", "d"], []),
            new MetroSnapshotLine("named_1", "1号线", "#C02323", "metro", ["a", "b"], []),
            new MetroSnapshotLine("named_1x", "1号线（快线）", "#C02323", "metro", ["a", "b", "d"], []),
            new MetroSnapshotLine("ten_a", "10号线", "#0FBA7C", "metro", ["b", "c"], []),
            new MetroSnapshotLine("ten_b", "10号线", "#28D4A4", "metro", ["b", "c", "d"], [])
        ]);

    PortableRenderOptions options = new PortableRenderOptions
    {
        LayoutMode = PortableLayoutMode.Geographic,
        MergeServiceFamilies = true
    };
    XDocument portable = XDocument.Parse(new PortableMetroSvgRenderer().Render(snapshot, options).Svg);
    List<XElement> portableRoutes = portable.Descendants()
        .Where(element => (string?)element.Attribute("class") == "route")
        .ToList();
    Assert(portableRoutes.Count == 5,
        $"Portable renderer family count was unexpected: expected 5 routes, got {portableRoutes.Count}.");
    Assert(portableRoutes.Count(route => (string?)route.Attribute("data-display-family") == "地铁路线工具") == 3,
        "Portable renderer did not keep the three distinct-color tool-named lines separate.");
    Assert(portableRoutes.Count(route => (string?)route.Attribute("data-display-family") == "1号线") == 1,
        "Portable renderer no longer merges same-name same-color service variants.");
    Assert(portableRoutes.Count(route => (string?)route.Attribute("data-display-family") == "10号线") == 1,
        "Portable renderer split a numbered family whose player colors drift apart (Zhaoqing shared-corridor case).");

    MetroExportDocument document = new()
    {
        SchemaVersion = 1,
        City = new CityInfo { Name = "Family City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation { Id = "a", Name = "甲站", Position = new MetroPosition { X = 0, Z = 0 }, Lines = ["tool_1", "tool_2", "tool_3", "named_1", "named_1x"] },
                new MetroStation { Id = "b", Name = "乙站", Position = new MetroPosition { X = 100, Z = 0 }, Lines = ["tool_1", "named_1", "named_1x"] },
                new MetroStation { Id = "c", Name = "丙站", Position = new MetroPosition { X = 100, Z = 100 }, Lines = ["tool_2"] },
                new MetroStation { Id = "d", Name = "丁站", Position = new MetroPosition { X = 0, Z = 100 }, Lines = ["tool_3", "named_1x"] }
            ],
            Lines =
            [
                new MetroLine { Id = "tool_1", Name = "地铁路线工具", Color = "#29DB8E", Stops = ["a", "b"] },
                new MetroLine { Id = "tool_2", Name = "地铁路线工具", Color = "#B6C023", Stops = ["a", "c"] },
                new MetroLine { Id = "tool_3", Name = "地铁路线工具", Color = "#236AC0", Stops = ["a", "d"] },
                new MetroLine { Id = "named_1", Name = "1号线", Color = "#C02323", Stops = ["a", "b"] },
                new MetroLine { Id = "named_1x", Name = "1号线（快线）", Color = "#C02323", Stops = ["a", "b", "d"] },
                new MetroLine { Id = "ten_a", Name = "10号线", Color = "#0FBA7C", Stops = ["b", "c"] },
                new MetroLine { Id = "ten_b", Name = "10号线", Color = "#28D4A4", Stops = ["b", "c", "d"] }
            ]
        }
    };

    XDocument desktop = XDocument.Parse(new MetroSvgRenderer().Render(document).Svg);
    List<string> legendLabels = desktop.Descendants()
        .Where(element => element.Name.LocalName == "text" && (string?)element.Attribute("class") == "legend-label")
        .Select(element => element.Value)
        .ToList();
    Assert(legendLabels.Count(label => label == "地铁路线工具") == 3,
        $"Desktop renderer merged distinct-color families: legend shows {legendLabels.Count(label => label == "地铁路线工具")} tool-named entries instead of 3.");
    Assert(legendLabels.Count(label => label == "1号线") == 1,
        "Desktop renderer no longer merges same-name same-color service variants into one legend entry.");
    Assert(legendLabels.Count(label => label == "10号线") == 1,
        "Desktop renderer split a numbered family whose player colors drift apart (Zhaoqing shared-corridor case).");
}

static void ExporterResolvesAutoNamedRouteNames()
{
    string exporter = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "CS2 Metro", "RealMetroJsonExporter.cs"));

    Assert(exporter.Contains("TryGetCustomName", StringComparison.Ordinal),
        "Exporter no longer prefers the player-typed custom route name.");
    Assert(exporter.Contains("BuildGeneratedLineName(routeNumber)", StringComparison.Ordinal),
        "Exporter no longer rebuilds numbered names for auto-named routes (GetRenderedLabelName returns the route tool prefab name for them).");
    Assert(exporter.Contains("地铁 {0} 号线", StringComparison.Ordinal) && exporter.Contains("Metro Line {0}", StringComparison.Ordinal),
        "Exporter generated-name templates are missing.");
    Assert(exporter.Contains("(source: {lineNameSource})", StringComparison.Ordinal),
        "Exporter diagnostics no longer record the line-name source.");
}

static void InGamePreviewPassesSheetLanguageToRenderer()
{
    string repositoryRoot = FindRepositoryRoot();
    string service = File.ReadAllText(Path.Combine(repositoryRoot, "CS2 Metro", "InGamePreviewRenderService.cs"));
    string controller = File.ReadAllText(Path.Combine(repositoryRoot, "CS2 Metro", "InGamePreviewUISystem.cs"));

    Assert(service.Contains("bool useChineseMapText", StringComparison.Ordinal),
        "Preview render service no longer accepts the sheet-language flag.");
    Assert(service.Contains("options.TitleSuffix = \"地铁线路图\"", StringComparison.Ordinal),
        "Preview render service no longer localizes the sheet title for Chinese.");
    Assert(service.Contains("options.LegendHeader = \"线路\"", StringComparison.Ordinal),
        "Preview render service no longer localizes the legend header for Chinese.");
    Assert(service.Contains("{0}|{1}|{2}|{3}|{4}", StringComparison.Ordinal),
        "Preview render cache key no longer includes the sheet language.");
    Assert(controller.Contains("ShouldUseChineseMapText()", StringComparison.Ordinal),
        "Preview controller no longer resolves the sheet language from the interface language.");
    Assert(controller.Contains("QueueRequest(ref m_RenderRequested);", StringComparison.Ordinal),
        "Interface-language changes no longer queue a preview re-render.");
}

static void InGamePreviewGivesSubtleSchematicViewerGuidance()
{
    string script = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "CS2 Metro", "CS2 Metro.mjs"));

    Assert(script.Contains("示意图预览仍在优化；需要完整效果时建议使用桌面 Viewer。", StringComparison.Ordinal), "Chinese schematic Viewer guidance is missing.");
    Assert(script.Contains("Schematic preview is still being refined; use the desktop Viewer for the most reliable result.", StringComparison.Ordinal), "English schematic Viewer guidance is missing.");
    Assert(script.Contains("state.layout !== \"geographic\"", StringComparison.Ordinal), "Schematic Viewer guidance is no longer limited to non-geographic layouts.");
    Assert(script.Contains("opacity: 0.82", StringComparison.Ordinal), "Schematic Viewer guidance is no longer visually subdued.");
}

static void InGamePreviewCoalescesRedundantRenderWork()
{
    string controller = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "CS2 Metro", "InGamePreviewUISystem.cs"))
        .Replace("\r\n", "\n", StringComparison.Ordinal);

    Assert(
        controller.Contains("private void ProcessRefresh()\n        {\n            // Refresh captures and renders the latest options, so an older queued option render is redundant.\n            DiscardRequest(ref m_RenderRequested);", StringComparison.Ordinal),
        "Refresh no longer discards a redundant queued option render.");
    Assert(
        controller.Contains("DiscardRequest(ref m_RefreshRequested);\n                DiscardRequest(ref m_RenderRequested);\n                RenderCurrent(\"json-exported\");", StringComparison.Ordinal),
        "Successful JSON export no longer coalesces queued refresh/render work before rendering the latest capture.");
    Assert(
        controller.Contains("private void ClearPreview(string status, string notice, string error)\n        {\n            DiscardRequest(ref m_RenderRequested);\n            DiscardRequest(ref m_SaveSvgRequested);", StringComparison.Ordinal),
        "Clearing the preview no longer clears stale render/save requests.");
}

static void InGamePreviewPublishesCategorizedRuntimeTelemetry()
{
    string controller = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "CS2 Metro", "InGamePreviewUISystem.cs"));
    string captureService = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "CS2 Metro", "MetroNetworkSnapshotService.cs"));

    foreach (string field in new[] { "captureMs", "renderMs", "rendererMs", "renderCacheEntries", "renderCacheHit", "openCount", "coalescedRequests" })
    {
        Assert(controller.Contains("\"" + field + "\"", StringComparison.Ordinal), $"Preview state no longer publishes {field} telemetry.");
    }

    foreach (string category in new[] { "[Lifecycle]", "[Capture]", "[Render]", "[Export]", "[Save]", "[Settings]" })
    {
        Assert(controller.Contains(category, StringComparison.Ordinal), $"Preview logs no longer include the {category} category.");
    }

    Assert(captureService.Contains("Stopwatch.StartNew()", StringComparison.Ordinal), "Snapshot capture timing is no longer measured at the ECS boundary.");
    Assert(captureService.Contains("CaptureMilliseconds", StringComparison.Ordinal), "Snapshot capture timing is no longer stored with the capture.");
}

static void InGamePreviewRenderCacheIsBoundedLru()
{
    string service = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "CS2 Metro", "InGamePreviewRenderService.cs"));

    Assert(service.Contains("internal const int MaxCacheEntries = 4", StringComparison.Ordinal), "Preview render cache capacity changed unexpectedly.");
    Assert(service.Contains("TouchCacheKey(cacheKey);", StringComparison.Ordinal), "Preview render cache no longer refreshes recency on access.");
    Assert(service.Contains("CacheOrder.Remove(cacheKey);", StringComparison.Ordinal), "Preview render cache no longer removes an existing LRU entry before touching it.");
    Assert(service.Contains("while (CacheOrder.Count > MaxCacheEntries)", StringComparison.Ordinal), "Preview render cache is no longer bounded.");
    Assert(service.Contains("WasCacheHit", StringComparison.Ordinal), "Preview render cache no longer reports cache hits.");
}

static void ClosingInGamePreviewCancelsPendingVisualWork()
{
    string controller = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "CS2 Metro", "InGamePreviewUISystem.cs"))
        .Replace("\r\n", "\n", StringComparison.Ordinal);

    Assert(
        controller.Contains("if (!open)\n            {\n                DiscardRequest(ref m_RefreshRequested);\n                DiscardRequest(ref m_RenderRequested);\n                DiscardRequest(ref m_SaveSvgRequested);", StringComparison.Ordinal),
        "Closing the preview no longer cancels pending refresh/render/save work.");
    Assert(
        !controller.Contains("DiscardRequest(ref m_ExportJsonRequested);", StringComparison.Ordinal),
        "Closing the preview must not discard an explicit JSON export request.");
}

static void LayoutScoreReportsCleanMetricsForOctilinearCorner()
{
    MetroExportDocument document = CreateSchematicOverlapDocument(
        new SchematicLineSpec("line_2", "Line 2", ["station_a", "station_b", "station_c"]));

    SvgRenderResult result = new MetroSvgRenderer().Render(document, new SvgRenderOptions());
    Assert(result.LayoutScore is not null, "Geographic render did not compute a layout score.");

    SchematicLayoutScore score = result.LayoutScore!;
    Assert(score.StationCount == 3, $"Layout score station count was {score.StationCount}, expected 3.");
    Assert(score.EdgeCount == 2, $"Layout score edge count was {score.EdgeCount}, expected 2.");
    Assert(score.OctilinearEdgeRatio == 1, $"Axis-aligned corner should be fully octilinear, ratio was {score.OctilinearEdgeRatio}.");
    Assert(score.RouteCrossingCount == 0, $"Axis-aligned corner should have no crossings, found {score.RouteCrossingCount}.");
    Assert(score.BendCount == 1, $"Axis-aligned corner should have one bend, found {score.BendCount}.");
}

static MetroExportDocument CreateSchematicOverlapDocument(params SchematicLineSpec[] lineSpecs)
{
    string[] allLineIds = lineSpecs.Select(spec => spec.Id).ToArray();
    MetroNetwork network = new()
    {
        Stations =
        [
            new MetroStation
            {
                Id = "station_a",
                Name = "Station A",
                Position = new MetroPosition { X = 0, Z = 0 },
                Lines = allLineIds.ToList()
            },
            new MetroStation
            {
                Id = "station_b",
                Name = "Station B",
                Position = new MetroPosition { X = 100, Z = 0 },
                Lines = allLineIds.ToList()
            },
            new MetroStation
            {
                Id = "station_c",
                Name = "Station C",
                Position = new MetroPosition { X = 100, Z = 100 },
                Lines = allLineIds.ToList()
            }
        ],
        Lines = []
    };

    string[] colors = ["#005EB8", "#00A859", "#D71920", "#F58220"];
    for (int i = 0; i < lineSpecs.Length; i++)
    {
        SchematicLineSpec spec = lineSpecs[i];
        network.Lines.Add(new MetroLine
        {
            Id = spec.Id,
            Name = spec.Name,
            Color = colors[i % colors.Length],
            Mode = "metro",
            Stops = spec.Stops.ToList()
        });
    }

    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Schematic Overlap City" },
        Network = network
    };
}

static MetroExportDocument CreateSchematicMapNearOctilinearDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Octilinear City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "Station A",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_1"]
                },
                new MetroStation
                {
                    Id = "station_b",
                    Name = "Station B",
                    Position = new MetroPosition { X = 100, Z = 8 },
                    Lines = ["line_1", "line_2"]
                },
                new MetroStation
                {
                    Id = "station_c",
                    Name = "Station C",
                    Position = new MetroPosition { X = 205, Z = 18 },
                    Lines = ["line_1"]
                },
                new MetroStation
                {
                    Id = "station_d",
                    Name = "Station D",
                    Position = new MetroPosition { X = 100, Z = 108 },
                    Lines = ["line_2"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_1",
                    Name = "Line 1",
                    Color = "#00A859",
                    Mode = "metro",
                    Stops = ["station_a", "station_b", "station_c"]
                },
                new MetroLine
                {
                    Id = "line_2",
                    Name = "Line 2",
                    Color = "#3366CC",
                    Mode = "metro",
                    Stops = ["station_d", "station_b"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicMapShallowKinkDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Shallow Kink City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "A",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_1"]
                },
                new MetroStation
                {
                    Id = "station_b",
                    Name = "B",
                    Position = new MetroPosition { X = 95, Z = 12 },
                    Lines = ["line_1"]
                },
                new MetroStation
                {
                    Id = "station_c",
                    Name = "C",
                    Position = new MetroPosition { X = 190, Z = 0 },
                    Lines = ["line_1"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_1",
                    Name = "Line 1",
                    Color = "#2AED33",
                    Mode = "metro",
                    Stops = ["station_a", "station_b", "station_c"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicMapSameVisibleLaneBranchDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Visible Lane Branch City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "A",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_7"]
                },
                new MetroStation
                {
                    Id = "station_b",
                    Name = "Shared B",
                    Position = new MetroPosition { X = 100, Z = 60 },
                    Lines = ["line_7", "line_7_branch"]
                },
                new MetroStation
                {
                    Id = "station_c",
                    Name = "Shared C",
                    Position = new MetroPosition { X = 200, Z = 0 },
                    Lines = ["line_7", "line_7_branch"]
                },
                new MetroStation
                {
                    Id = "station_d",
                    Name = "D",
                    Position = new MetroPosition { X = 320, Z = 0 },
                    Lines = ["line_7"]
                },
                new MetroStation
                {
                    Id = "station_e",
                    Name = "E",
                    Position = new MetroPosition { X = 320, Z = 120 },
                    Lines = ["line_7_branch"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_7",
                    Name = "7号线",
                    Color = "#14E7D9",
                    Mode = "metro",
                    Stops = ["station_a", "station_b", "station_c", "station_d"]
                },
                new MetroLine
                {
                    Id = "line_7_branch",
                    Name = "7号线支线",
                    Color = "#14E7D9",
                    Mode = "metro",
                    Stops = ["station_b", "station_c", "station_e"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicMapLockedNonOctilinearSegmentDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Locked Segment City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "Station A",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_1", "anchor_a"]
                },
                new MetroStation
                {
                    Id = "station_b",
                    Name = "Station B",
                    Position = new MetroPosition { X = 600, Z = 210 },
                    Lines = ["line_1", "anchor_b"]
                },
                new MetroStation
                {
                    Id = "station_a_north",
                    Name = "A North",
                    Position = new MetroPosition { X = 0, Z = -160 },
                    Lines = ["anchor_a"]
                },
                new MetroStation
                {
                    Id = "station_a_south",
                    Name = "A South",
                    Position = new MetroPosition { X = 0, Z = 160 },
                    Lines = ["anchor_a"]
                },
                new MetroStation
                {
                    Id = "station_b_north",
                    Name = "B North",
                    Position = new MetroPosition { X = 600, Z = 50 },
                    Lines = ["anchor_b"]
                },
                new MetroStation
                {
                    Id = "station_b_south",
                    Name = "B South",
                    Position = new MetroPosition { X = 600, Z = 370 },
                    Lines = ["anchor_b"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_1",
                    Name = "Line 1",
                    Color = "#00A859",
                    Mode = "metro",
                    Stops = ["station_a", "station_b"]
                },
                new MetroLine
                {
                    Id = "anchor_a",
                    Name = "Anchor A",
                    Color = "#999999",
                    Mode = "metro",
                    Stops = ["station_a_north", "station_a", "station_a_south"]
                },
                new MetroLine
                {
                    Id = "anchor_b",
                    Name = "Anchor B",
                    Color = "#777777",
                    Mode = "metro",
                    Stops = ["station_b_north", "station_b", "station_b_south"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicMapShortNonOctilinearSegmentDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Compact Segment City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "Station A",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_1", "context_line"]
                },
                new MetroStation
                {
                    Id = "station_b",
                    Name = "Station B",
                    Position = new MetroPosition { X = 90, Z = 150 },
                    Lines = ["line_1", "anchor_b"]
                },
                new MetroStation
                {
                    Id = "station_b_north",
                    Name = "B North",
                    Position = new MetroPosition { X = 90, Z = -20 },
                    Lines = ["anchor_b"]
                },
                new MetroStation
                {
                    Id = "station_b_south",
                    Name = "B South",
                    Position = new MetroPosition { X = 90, Z = 320 },
                    Lines = ["anchor_b"]
                },
                new MetroStation
                {
                    Id = "context_west",
                    Name = "Context West",
                    Position = new MetroPosition { X = -900, Z = -420 },
                    Lines = ["context_line"]
                },
                new MetroStation
                {
                    Id = "context_east",
                    Name = "Context East",
                    Position = new MetroPosition { X = 900, Z = 420 },
                    Lines = ["context_line"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_1",
                    Name = "Line 1",
                    Color = "#00A859",
                    Mode = "metro",
                    Stops = ["station_a", "station_b"]
                },
                new MetroLine
                {
                    Id = "context_line",
                    Name = "Context Line",
                    Color = "#999999",
                    Mode = "metro",
                    Stops = ["context_west", "station_a", "context_east"]
                },
                new MetroLine
                {
                    Id = "anchor_b",
                    Name = "Anchor B",
                    Color = "#777777",
                    Mode = "metro",
                    Stops = ["station_b_north", "station_b", "station_b_south"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicMapMirroredOutAndBackDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Out And Back City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "A",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_8"]
                },
                new MetroStation
                {
                    Id = "station_b",
                    Name = "B",
                    Position = new MetroPosition { X = 100, Z = 20 },
                    Lines = ["line_8"]
                },
                new MetroStation
                {
                    Id = "station_c",
                    Name = "C",
                    Position = new MetroPosition { X = 210, Z = 55 },
                    Lines = ["line_8"]
                },
                new MetroStation
                {
                    Id = "station_d",
                    Name = "D",
                    Position = new MetroPosition { X = 320, Z = 90 },
                    Lines = ["line_8"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_8",
                    Name = "Line 8",
                    Color = "#E56800",
                    Mode = "metro",
                    Stops = ["station_a", "station_b", "station_c", "station_d", "station_c", "station_b", "station_a"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicMapNonAdjacentOverlapDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Overlap City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "A",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_8"]
                },
                new MetroStation
                {
                    Id = "station_b",
                    Name = "B",
                    Position = new MetroPosition { X = 120, Z = 35 },
                    Lines = ["line_8"]
                },
                new MetroStation
                {
                    Id = "station_c",
                    Name = "C",
                    Position = new MetroPosition { X = 260, Z = 70 },
                    Lines = ["line_8"]
                },
                new MetroStation
                {
                    Id = "station_d",
                    Name = "D",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_8"]
                },
                new MetroStation
                {
                    Id = "station_e",
                    Name = "E",
                    Position = new MetroPosition { X = 120, Z = -45 },
                    Lines = ["line_8"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_8",
                    Name = "Line 8",
                    Color = "#E56800",
                    Mode = "metro",
                    Stops = ["station_a", "station_b", "station_c", "station_d", "station_e"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicMapCurvedOrdinaryRunDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Linearized City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "A",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_3"]
                },
                new MetroStation
                {
                    Id = "station_b",
                    Name = "B",
                    Position = new MetroPosition { X = 90, Z = 28 },
                    Lines = ["line_3"]
                },
                new MetroStation
                {
                    Id = "station_c",
                    Name = "C",
                    Position = new MetroPosition { X = 180, Z = -18 },
                    Lines = ["line_3"]
                },
                new MetroStation
                {
                    Id = "station_d",
                    Name = "D",
                    Position = new MetroPosition { X = 270, Z = 12 },
                    Lines = ["line_3"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_3",
                    Name = "Line 3",
                    Color = "#E91E63",
                    Mode = "metro",
                    Stops = ["station_a", "station_b", "station_c", "station_d"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicMapAnchorBoundedCorridorDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Anchor Corridor City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "A",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_1", "line_anchor_a"]
                },
                new MetroStation
                {
                    Id = "station_b",
                    Name = "B",
                    Position = new MetroPosition { X = 105, Z = 22 },
                    Lines = ["line_1"]
                },
                new MetroStation
                {
                    Id = "station_c",
                    Name = "C",
                    Position = new MetroPosition { X = 225, Z = -16 },
                    Lines = ["line_1"]
                },
                new MetroStation
                {
                    Id = "station_d",
                    Name = "D",
                    Position = new MetroPosition { X = 360, Z = 36 },
                    Lines = ["line_1", "line_anchor_d"]
                },
                new MetroStation
                {
                    Id = "station_a_branch_west",
                    Name = "A West",
                    Position = new MetroPosition { X = -120, Z = 0 },
                    Lines = ["line_anchor_a"]
                },
                new MetroStation
                {
                    Id = "station_a_branch_north",
                    Name = "A North",
                    Position = new MetroPosition { X = 0, Z = 120 },
                    Lines = ["line_anchor_a"]
                },
                new MetroStation
                {
                    Id = "station_d_branch_east",
                    Name = "D East",
                    Position = new MetroPosition { X = 480, Z = 36 },
                    Lines = ["line_anchor_d"]
                },
                new MetroStation
                {
                    Id = "station_d_branch_south",
                    Name = "D South",
                    Position = new MetroPosition { X = 360, Z = -84 },
                    Lines = ["line_anchor_d"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_1",
                    Name = "Line 1",
                    Color = "#3366CC",
                    Mode = "metro",
                    Stops = ["station_a", "station_b", "station_c", "station_d"]
                },
                new MetroLine
                {
                    Id = "line_anchor_a",
                    Name = "Anchor A",
                    Color = "#888888",
                    Mode = "metro",
                    Stops = ["station_a_branch_west", "station_a", "station_a_branch_north"]
                },
                new MetroLine
                {
                    Id = "line_anchor_d",
                    Name = "Anchor D",
                    Color = "#999999",
                    Mode = "metro",
                    Stops = ["station_d_branch_south", "station_d", "station_d_branch_east"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicMapLongGapDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Long Gap City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "A",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_9"]
                },
                new MetroStation
                {
                    Id = "station_b",
                    Name = "B",
                    Position = new MetroPosition { X = 100, Z = 12 },
                    Lines = ["line_9"]
                },
                new MetroStation
                {
                    Id = "station_c",
                    Name = "C",
                    Position = new MetroPosition { X = 760, Z = -16 },
                    Lines = ["line_9"]
                },
                new MetroStation
                {
                    Id = "station_d",
                    Name = "D",
                    Position = new MetroPosition { X = 860, Z = 8 },
                    Lines = ["line_9"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_9",
                    Name = "Line 9",
                    Color = "#6F4A8E",
                    Mode = "metro",
                    Stops = ["station_a", "station_b", "station_c", "station_d"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicMapLocalClearanceDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Clearance City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "line1_a",
                    Name = "Line 1 A",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_1"]
                },
                new MetroStation
                {
                    Id = "line1_b",
                    Name = "Line 1 B",
                    Position = new MetroPosition { X = 100, Z = 0 },
                    Lines = ["line_1"]
                },
                new MetroStation
                {
                    Id = "line1_c",
                    Name = "Line 1 C",
                    Position = new MetroPosition { X = 200, Z = 0 },
                    Lines = ["line_1"]
                },
                new MetroStation
                {
                    Id = "line3_a",
                    Name = "Line 3 A",
                    Position = new MetroPosition { X = 40, Z = 0 },
                    Lines = ["line_3"]
                },
                new MetroStation
                {
                    Id = "line3_b",
                    Name = "Line 3 B",
                    Position = new MetroPosition { X = 160, Z = 0 },
                    Lines = ["line_3"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_1",
                    Name = "Line 1",
                    Color = "#00A859",
                    Mode = "metro",
                    Stops = ["line1_a", "line1_b", "line1_c"]
                },
                new MetroLine
                {
                    Id = "line_3",
                    Name = "Line 3",
                    Color = "#E91E63",
                    Mode = "metro",
                    Stops = ["line3_a", "line3_b"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateCloseSchematicStationDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Close Schematic City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_a",
                    Name = "A",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_close"]
                },
                new MetroStation
                {
                    Id = "station_b",
                    Name = "B",
                    Position = new MetroPosition { X = 28, Z = 0 },
                    Lines = ["line_close"]
                },
                new MetroStation
                {
                    Id = "station_c",
                    Name = "C",
                    Position = new MetroPosition { X = 1000, Z = 0 },
                    Lines = []
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_close",
                    Name = "Line Close",
                    Color = "#005EB8",
                    Mode = "metro",
                    Stops = ["station_a", "station_b"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicV2BranchingSharedEdgeDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Branching Shared Edge City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_line3_before",
                    Name = "Line 3 Before",
                    Position = new MetroPosition { X = -200, Z = -80 },
                    Lines = ["line_3"]
                },
                new MetroStation
                {
                    Id = "station_line4_before",
                    Name = "Line 4 Before",
                    Position = new MetroPosition { X = -200, Z = 80 },
                    Lines = ["line_4"]
                },
                new MetroStation
                {
                    Id = "station_shared_start",
                    Name = "Shared Start",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_3", "line_4"]
                },
                new MetroStation
                {
                    Id = "station_shared_end",
                    Name = "Shared End",
                    Position = new MetroPosition { X = 120, Z = 0 },
                    Lines = ["line_3", "line_4"]
                },
                new MetroStation
                {
                    Id = "station_line3_after",
                    Name = "Line 3 After",
                    Position = new MetroPosition { X = 260, Z = -80 },
                    Lines = ["line_3"]
                },
                new MetroStation
                {
                    Id = "station_line4_after",
                    Name = "Line 4 After",
                    Position = new MetroPosition { X = 260, Z = 80 },
                    Lines = ["line_4"]
                },
                new MetroStation
                {
                    Id = "station_line4_terminal",
                    Name = "Line 4 Terminal",
                    Position = new MetroPosition { X = 420, Z = 120 },
                    Lines = ["line_4"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_3",
                    Name = "Line 3",
                    Color = "#ED2A2A",
                    Mode = "metro",
                    Stops = ["station_line3_before", "station_shared_start", "station_shared_end", "station_line3_after"]
                },
                new MetroLine
                {
                    Id = "line_4",
                    Name = "Line 4",
                    Color = "#DE2FFF",
                    Mode = "metro",
                    Stops = ["station_line4_before", "station_shared_start", "station_shared_end", "station_line4_after", "station_line4_terminal"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicV2ExactSharedPlatformDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Exact Shared Platform City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                // Stubs leave the shared chain at exactly 45 degrees and every edge
                // is the same length, so the schematic-map normalization passes have
                // nothing to move. The chain itself is what the test is about: an
                // off-heading fixture gets straightened, and the straightening is
                // what breaks the shared run, not the corridor detector.
                new MetroStation { Id = "station_3_west", Name = "Line 3 West", Position = new MetroPosition { X = -100, Z = 100 }, Lines = ["line_3"] },
                new MetroStation { Id = "station_4_west", Name = "Line 4 West", Position = new MetroPosition { X = -100, Z = -100 }, Lines = ["line_4"] },
                new MetroStation { Id = "station_shared_a", Name = "Shared A", Position = new MetroPosition { X = 0, Z = 0 }, Lines = ["line_3", "line_4"] },
                new MetroStation { Id = "station_shared_b", Name = "Shared B", Position = new MetroPosition { X = 100, Z = 0 }, Lines = ["line_3", "line_4"] },
                new MetroStation { Id = "station_shared_c", Name = "Shared C", Position = new MetroPosition { X = 200, Z = 0 }, Lines = ["line_3", "line_4"] },
                new MetroStation { Id = "station_3_east", Name = "Line 3 East", Position = new MetroPosition { X = 300, Z = 100 }, Lines = ["line_3"] },
                new MetroStation { Id = "station_4_east", Name = "Line 4 East", Position = new MetroPosition { X = 300, Z = -100 }, Lines = ["line_4"] }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_3",
                    Name = "Line 3",
                    Color = "#D71920",
                    Mode = "metro",
                    Stops = ["station_3_west", "station_shared_a", "station_shared_b", "station_shared_c", "station_3_east"]
                },
                new MetroLine
                {
                    Id = "line_4",
                    Name = "Line 4",
                    Color = "#92278F",
                    Mode = "metro",
                    Stops = ["station_4_west", "station_shared_a", "station_shared_b", "station_shared_c", "station_4_east"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicV2ExpressExactSharedEdgeDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Express Exact Shared Edge City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation { Id = "station_a", Name = "A", Position = new MetroPosition { X = 0, Z = 0 }, Lines = ["line_7", "line_10_local", "line_10_express"] },
                new MetroStation { Id = "station_b", Name = "B", Position = new MetroPosition { X = 100, Z = 0 }, Lines = ["line_7", "line_10_local", "line_10_express"] },
                new MetroStation { Id = "station_7_west", Name = "7 West", Position = new MetroPosition { X = -120, Z = -60 }, Lines = ["line_7"] },
                new MetroStation { Id = "station_10_east", Name = "10 East", Position = new MetroPosition { X = 220, Z = 60 }, Lines = ["line_10_local", "line_10_express"] }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_7",
                    Name = "Line 7",
                    Color = "#00FFFB",
                    Mode = "metro",
                    Stops = ["station_7_west", "station_a", "station_b"]
                },
                new MetroLine
                {
                    Id = "line_10_local",
                    Name = "Line 10 (Local)",
                    Color = "#0FBA7C",
                    Mode = "metro",
                    Stops = ["station_a", "station_b", "station_10_east"]
                },
                new MetroLine
                {
                    Id = "line_10_express",
                    Name = "Line 10 (Express)",
                    Color = "#0FBA7C",
                    Mode = "metro",
                    Stops = ["station_a", "station_b"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicV2ThreeFamilyExactSharedEdgeDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Three Family Exact Shared Edge City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation { Id = "station_a", Name = "A", Position = new MetroPosition { X = 0, Z = 0 }, Lines = ["line_1", "line_2", "line_7"] },
                new MetroStation { Id = "station_b", Name = "B", Position = new MetroPosition { X = 100, Z = 0 }, Lines = ["line_1", "line_2", "line_7"] },
                new MetroStation { Id = "station_1_west", Name = "1 West", Position = new MetroPosition { X = -120, Z = -80 }, Lines = ["line_1"] },
                new MetroStation { Id = "station_2_west", Name = "2 West", Position = new MetroPosition { X = -120, Z = 0 }, Lines = ["line_2"] },
                new MetroStation { Id = "station_7_west", Name = "7 West", Position = new MetroPosition { X = -120, Z = 80 }, Lines = ["line_7"] }
            ],
            Lines =
            [
                new MetroLine { Id = "line_1", Name = "Line 1", Color = "#2AED33", Mode = "metro", Stops = ["station_1_west", "station_a", "station_b"] },
                new MetroLine { Id = "line_2", Name = "Line 2", Color = "#342AED", Mode = "metro", Stops = ["station_2_west", "station_a", "station_b"] },
                new MetroLine { Id = "line_7", Name = "Line 7", Color = "#00FFFB", Mode = "metro", Stops = ["station_7_west", "station_a", "station_b"] }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicV2BranchSharedPlatformDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Branch Shared Platform City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation { Id = "station_a", Name = "A", Position = new MetroPosition { X = 0, Z = 0 }, Lines = ["line_5", "line_7", "line_7_branch"] },
                new MetroStation { Id = "station_b", Name = "B", Position = new MetroPosition { X = 100, Z = 0 }, Lines = ["line_5", "line_7", "line_7_branch"] },
                // Approaches on exact 45/0/-45 headings; see the exact-shared-platform
                // fixture for why the geometry has to start octilinear.
                new MetroStation { Id = "station_5_west", Name = "5 West", Position = new MetroPosition { X = -100, Z = 100 }, Lines = ["line_5"] },
                new MetroStation { Id = "station_7_west", Name = "7 West", Position = new MetroPosition { X = -100, Z = 0 }, Lines = ["line_7"] },
                new MetroStation { Id = "station_7_branch_west", Name = "7 Branch West", Position = new MetroPosition { X = -100, Z = -100 }, Lines = ["line_7_branch"] }
            ],
            Lines =
            [
                new MetroLine { Id = "line_5", Name = "Line 5", Color = "#6A00C2", Mode = "metro", Stops = ["station_5_west", "station_a", "station_b"] },
                new MetroLine { Id = "line_7", Name = "Line 7", Color = "#00FFE6", Mode = "metro", Stops = ["station_7_west", "station_a", "station_b"] },
                new MetroLine { Id = "line_7_branch", Name = "Line 7 Branch", Color = "#00FFE6", Mode = "metro", Stops = ["station_7_branch_west", "station_a", "station_b"] }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicV2SideOrderedSharedPlatformDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Side Ordered Shared Platform City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation { Id = "station_a", Name = "A", Position = new MetroPosition { X = 0, Z = 0 }, Lines = ["line_5", "line_7"] },
                new MetroStation { Id = "station_b", Name = "B", Position = new MetroPosition { X = 100, Z = 0 }, Lines = ["line_5", "line_7"] },
                new MetroStation { Id = "station_5_south", Name = "5 South", Position = new MetroPosition { X = -120, Z = 80 }, Lines = ["line_5"] },
                new MetroStation { Id = "station_7_north", Name = "7 North", Position = new MetroPosition { X = -120, Z = -80 }, Lines = ["line_7"] }
            ],
            Lines =
            [
                new MetroLine { Id = "line_5", Name = "Line 5", Color = "#6A00C2", Mode = "metro", Stops = ["station_5_south", "station_a", "station_b"] },
                new MetroLine { Id = "line_7", Name = "Line 7", Color = "#00FFE6", Mode = "metro", Stops = ["station_7_north", "station_a", "station_b"] }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicV2SharedCorridorDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Schematic Shared Corridor City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_airport",
                    Name = "Airport",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_10_express", "line_10_local"]
                },
                new MetroStation
                {
                    Id = "station_city",
                    Name = "City",
                    Position = new MetroPosition { X = 0, Z = 120 },
                    Lines = ["line_2", "line_10_express"]
                },
                new MetroStation
                {
                    Id = "station_shared_start",
                    Name = "Shared Start",
                    IsInterchange = true,
                    Position = new MetroPosition { X = 120, Z = 60 },
                    Lines = ["line_2", "line_10_local"]
                },
                new MetroStation
                {
                    Id = "station_shared_end",
                    Name = "Shared End",
                    IsInterchange = true,
                    Position = new MetroPosition { X = 220, Z = 60 },
                    Lines = ["line_2", "line_10_express", "line_10_local"]
                },
                new MetroStation
                {
                    Id = "station_terminal_2",
                    Name = "Line 2 Terminal",
                    Position = new MetroPosition { X = 320, Z = 120 },
                    Lines = ["line_2"]
                },
                new MetroStation
                {
                    Id = "station_terminal_10",
                    Name = "Line 10 Terminal",
                    Position = new MetroPosition { X = 320, Z = 0 },
                    Lines = ["line_10_express", "line_10_local"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_10_express",
                    Name = "10号线（特快）",
                    Color = "#00843D",
                    Mode = "metro",
                    Stops = ["station_airport", "station_shared_end", "station_terminal_10"],
                    PathPoints = GeneratePathPoints(24, 0)
                },
                new MetroLine
                {
                    Id = "line_10_local",
                    Name = "10号线（站站停）",
                    Color = "#00843D",
                    Mode = "metro",
                    Stops = ["station_airport", "station_shared_start", "station_shared_end", "station_terminal_10"],
                    PathPoints = GeneratePathPoints(4, 0)
                },
                new MetroLine
                {
                    Id = "line_2",
                    Name = "2号线",
                    Color = "#005EB8",
                    Mode = "metro",
                    Stops = ["station_city", "station_shared_start", "station_shared_end", "station_terminal_2"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicV2GeometrySharedCorridorDocument()
{
    List<MetroPathPoint> sharedCorridor =
    [
        new() { X = 0, Z = 0 },
        new() { X = 80, Z = 0 },
        new() { X = 160, Z = 0 },
        new() { X = 240, Z = 0 },
        new() { X = 320, Z = 0 }
    ];

    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Geometry Shared Corridor City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_local_start",
                    Name = "Local Start",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_2"]
                },
                new MetroStation
                {
                    Id = "station_corridor_mid",
                    Name = "Corridor Mid",
                    Position = new MetroPosition { X = 160, Z = 0 },
                    Lines = ["line_2"]
                },
                new MetroStation
                {
                    Id = "station_corridor_mid_2",
                    Name = "Corridor Mid 2",
                    Position = new MetroPosition { X = 240, Z = 0 },
                    Lines = ["line_2"]
                },
                new MetroStation
                {
                    Id = "station_corridor_end",
                    Name = "Corridor End",
                    Position = new MetroPosition { X = 320, Z = 0 },
                    Lines = ["line_2", "line_10_express"]
                },
                new MetroStation
                {
                    Id = "station_line2_terminal",
                    Name = "Line 2 Terminal",
                    Position = new MetroPosition { X = 420, Z = 0 },
                    Lines = ["line_2"]
                },
                new MetroStation
                {
                    Id = "station_line10_terminal",
                    Name = "Line 10 Terminal",
                    Position = new MetroPosition { X = 420, Z = -90 },
                    Lines = ["line_10_express"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_2",
                    Name = "Line 2",
                    Color = "#005EB8",
                    Mode = "metro",
                    Stops = ["station_local_start", "station_corridor_mid", "station_corridor_mid_2", "station_corridor_end", "station_line2_terminal"],
                    PathPoints = sharedCorridor.Concat([new MetroPathPoint { X = 420, Z = 0 }]).ToList()
                },
                new MetroLine
                {
                    Id = "line_10_express",
                    Name = "Line 10 (Express)",
                    Color = "#00843D",
                    Mode = "metro",
                    Stops = ["station_local_start", "station_corridor_mid", "station_corridor_end", "station_line10_terminal"],
                    PathPoints =
                    [
                        ..sharedCorridor,
                        new MetroPathPoint { X = 360, Z = -30 },
                        new MetroPathPoint { X = 400, Z = -60 },
                        new MetroPathPoint { X = 420, Z = -90 }
                    ]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicV2GeometrySharedCorridorWithExpressFamilyDocument()
{
    MetroExportDocument document = CreateSchematicV2GeometrySharedCorridorDocument();
    MetroNetwork network = document.Network!;
    network.Lines ??= [];
    MetroLine expressLine = network.Lines!.Single(line => line.Id == "line_10_express");
    expressLine.Id = "line_10_local";
    expressLine.Name = "Line 10 (Local)";

    foreach (MetroStation station in network.Stations!)
    {
        if (station.Lines is null)
        {
            continue;
        }

        for (int i = 0; i < station.Lines.Count; i++)
        {
            if (station.Lines[i] == "line_10_express")
            {
                station.Lines[i] = "line_10_local";
            }
        }
    }

    network.Lines.Add(new MetroLine
    {
        Id = "line_10_express",
        Name = "Line 10 (Express)",
        Color = "#00843D",
        Mode = "metro",
        Stops = ["station_local_start", "station_line10_terminal"],
        PathPoints = expressLine.PathPoints!.ToList()
    });

    foreach (MetroStation station in network.Stations)
    {
        if (station.Id is "station_local_start" or "station_line10_terminal")
        {
            station.Lines ??= [];
            if (!station.Lines.Contains("line_10_express", StringComparer.Ordinal))
            {
                station.Lines.Add("line_10_express");
            }
        }
    }

    return document;
}

static MetroExportDocument CreateSchematicV2ServiceVariantSimplificationDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Service Variant City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation { Id = "station_a", Name = "A", Position = new MetroPosition { X = 0, Z = 0 }, Lines = ["line_10_local", "line_10_express"] },
                new MetroStation { Id = "station_b", Name = "B", Position = new MetroPosition { X = 100, Z = 0 }, Lines = ["line_10_local"] },
                new MetroStation { Id = "station_c", Name = "C", Position = new MetroPosition { X = 200, Z = 0 }, Lines = ["line_10_local"] },
                new MetroStation { Id = "station_d", Name = "D", Position = new MetroPosition { X = 300, Z = 0 }, Lines = ["line_10_local", "line_10_express"] },
                new MetroStation { Id = "station_e", Name = "E", Position = new MetroPosition { X = 400, Z = 0 }, Lines = ["line_10_local"] },
                new MetroStation { Id = "station_f", Name = "F", Position = new MetroPosition { X = 400, Z = -80 }, Lines = ["line_10_express"] }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_10_express",
                    Name = "Line 10 (Express)",
                    Color = "#00843D",
                    Mode = "metro",
                    Stops = ["station_a", "station_d", "station_f"],
                    PathPoints = GeneratePathPoints(20, 0)
                },
                new MetroLine
                {
                    Id = "line_10_local",
                    Name = "Line 10 (Local)",
                    Color = "#00843D",
                    Mode = "metro",
                    Stops = ["station_a", "station_b", "station_c", "station_d", "station_e"],
                    PathPoints = GeneratePathPoints(5, 0)
                }
            ]
        }
    };
}

static MetroExportDocument CreateTransitMapBadgeCollisionDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Badge Collision City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_west",
                    Name = "Very Long Western Terminal Station",
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_3", "line_4"]
                },
                new MetroStation
                {
                    Id = "station_mid",
                    Name = "Central Long Label Station",
                    Position = new MetroPosition { X = 100, Z = 0 },
                    Lines = ["line_3", "line_4"]
                },
                new MetroStation
                {
                    Id = "station_east",
                    Name = "Eastern Terminal",
                    Position = new MetroPosition { X = 220, Z = 0 },
                    Lines = ["line_3", "line_4"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_3",
                    Name = "3号线",
                    Color = "#D71920",
                    Mode = "metro",
                    Stops = ["station_west", "station_mid", "station_east"]
                },
                new MetroLine
                {
                    Id = "line_4",
                    Name = "4号线",
                    Color = "#92278F",
                    Mode = "metro",
                    Stops = ["station_west", "station_mid", "station_east"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicV2BacktrackingCanonicalRouteDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Backtracking Canonical Route City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation { Id = "station_a", Name = "A", Position = new MetroPosition { X = 0, Z = 0 }, Lines = ["line_10_local", "line_10_express"] },
                new MetroStation { Id = "station_b", Name = "B", Position = new MetroPosition { X = 100, Z = 0 }, Lines = ["line_10_local"] },
                new MetroStation { Id = "station_c", Name = "C", Position = new MetroPosition { X = 200, Z = 0 }, Lines = ["line_10_local"] },
                new MetroStation { Id = "station_d", Name = "D", Position = new MetroPosition { X = 300, Z = 0 }, Lines = ["line_10_local", "line_10_express"] }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_10_local",
                    Name = "Line 10 (Local)",
                    Color = "#00843D",
                    Mode = "metro",
                    Stops = ["station_a", "station_b", "station_c", "station_d", "station_c", "station_b"],
                    PathPoints = GeneratePathPoints(12, 0)
                },
                new MetroLine
                {
                    Id = "line_10_express",
                    Name = "Line 10 (Express)",
                    Color = "#00843D",
                    Mode = "metro",
                    Stops = ["station_a", "station_d"],
                    PathPoints = GeneratePathPoints(4, 0)
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicV2ZigzagTerminalTailDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Zigzag Terminal Tail City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation { Id = "station_anchor", Name = "Anchor", Position = new MetroPosition { X = 0, Z = 0 }, Lines = ["line_tail", "line_stub_east", "line_stub_west"], IsInterchange = true },
                new MetroStation { Id = "station_bend_a", Name = "Bend A", Position = new MetroPosition { X = 160, Z = -240 }, Lines = ["line_tail"] },
                new MetroStation { Id = "station_bend_b", Name = "Bend B", Position = new MetroPosition { X = -110, Z = -500 }, Lines = ["line_tail"] },
                new MetroStation { Id = "station_terminal", Name = "Terminal", Position = new MetroPosition { X = -20, Z = -760 }, Lines = ["line_tail"] },
                new MetroStation { Id = "station_east", Name = "East", Position = new MetroPosition { X = 420, Z = 0 }, Lines = ["line_stub_east"] },
                new MetroStation { Id = "station_west", Name = "West", Position = new MetroPosition { X = -420, Z = 0 }, Lines = ["line_stub_west"] }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_tail",
                    Name = "Tail Line",
                    Color = "#DE5D00",
                    Mode = "metro",
                    Stops = ["station_anchor", "station_bend_a", "station_bend_b", "station_terminal"]
                },
                new MetroLine
                {
                    Id = "line_stub_east",
                    Name = "East Stub",
                    Color = "#2AED33",
                    Mode = "metro",
                    Stops = ["station_anchor", "station_east"]
                },
                new MetroLine
                {
                    Id = "line_stub_west",
                    Name = "West Stub",
                    Color = "#342AED",
                    Mode = "metro",
                    Stops = ["station_anchor", "station_west"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicV2CrossingOnlyDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Crossing Only City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_west",
                    Name = "West",
                    Position = new MetroPosition { X = -120, Z = 0 },
                    Lines = ["line_2"]
                },
                new MetroStation
                {
                    Id = "station_east",
                    Name = "East",
                    Position = new MetroPosition { X = 120, Z = 0 },
                    Lines = ["line_2"]
                },
                new MetroStation
                {
                    Id = "station_north",
                    Name = "North",
                    Position = new MetroPosition { X = 0, Z = 120 },
                    Lines = ["line_10"]
                },
                new MetroStation
                {
                    Id = "station_south",
                    Name = "South",
                    Position = new MetroPosition { X = 0, Z = -120 },
                    Lines = ["line_10"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_2",
                    Name = "Line 2",
                    Color = "#005EB8",
                    Mode = "metro",
                    Stops = ["station_west", "station_east"],
                    PathPoints =
                    [
                        new MetroPathPoint { X = -120, Z = 0 },
                        new MetroPathPoint { X = 120, Z = 0 }
                    ]
                },
                new MetroLine
                {
                    Id = "line_10",
                    Name = "Line 10",
                    Color = "#00843D",
                    Mode = "metro",
                    Stops = ["station_north", "station_south"],
                    PathPoints =
                    [
                        new MetroPathPoint { X = 0, Z = 120 },
                        new MetroPathPoint { X = 0, Z = -120 }
                    ]
                }
            ]
        }
    };
}

static MetroExportDocument CreateSchematicMapStationCrossingDocument()
{
    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Station Crossing City" },
        Network = new MetroNetwork
        {
            Stations =
            [
                new MetroStation
                {
                    Id = "station_west",
                    Name = "West",
                    Position = new MetroPosition { X = -120, Z = 0 },
                    Lines = ["line_red"]
                },
                new MetroStation
                {
                    Id = "station_center",
                    Name = "Center",
                    IsInterchange = true,
                    Position = new MetroPosition { X = 0, Z = 0 },
                    Lines = ["line_red", "line_blue"]
                },
                new MetroStation
                {
                    Id = "station_east",
                    Name = "East",
                    Position = new MetroPosition { X = 120, Z = 0 },
                    Lines = ["line_red"]
                },
                new MetroStation
                {
                    Id = "station_north",
                    Name = "North",
                    Position = new MetroPosition { X = 0, Z = 120 },
                    Lines = ["line_blue"]
                },
                new MetroStation
                {
                    Id = "station_south",
                    Name = "South",
                    Position = new MetroPosition { X = 0, Z = -120 },
                    Lines = ["line_blue"]
                }
            ],
            Lines =
            [
                new MetroLine
                {
                    Id = "line_red",
                    Name = "Line 3",
                    Color = "#EE2722",
                    Mode = "metro",
                    Stops = ["station_west", "station_center", "station_east"]
                },
                new MetroLine
                {
                    Id = "line_blue",
                    Name = "Line 2",
                    Color = "#005EB8",
                    Mode = "metro",
                    Stops = ["station_north", "station_center", "station_south"]
                }
            ]
        }
    };
}

static MetroExportDocument CreateStationAnchorDocument(StationAnchorSpec station, ServiceLineSpec[] lineSpecs)
{
    MetroNetwork network = new()
    {
        Stations =
        [
            new MetroStation
            {
                Id = station.Id,
                Name = "Anchor Station",
                Position = new MetroPosition { X = station.X, Z = station.Z },
                Lines = station.Lines.ToList(),
                IsInterchange = station.IsInterchange
            }
        ],
        Lines = []
    };

    string[] colors = ["#00843D", "#005EB8", "#D71920", "#F58220"];
    for (int i = 0; i < lineSpecs.Length; i++)
    {
        ServiceLineSpec spec = lineSpecs[i];
        network.Lines.Add(new MetroLine
        {
            Id = spec.Id,
            Name = spec.Name,
            Color = colors[i % colors.Length],
            Mode = "metro",
            Stops = spec.Stops.ToList(),
            PathPoints = spec.PathPoints
        });
    }

    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Station Anchor City" },
        Network = network
    };
}

static MetroExportDocument CreateServiceFamilyDocument(params ServiceLineSpec[] lineSpecs)
{
    List<string> lineIds = lineSpecs.Select(spec => spec.Id).ToList();
    MetroNetwork network = new()
    {
        Stations =
        [
            new MetroStation
            {
                Id = "station_airport",
                Name = "机场北",
                Position = new MetroPosition { X = 0, Z = 0 },
                Lines = lineIds
            },
            new MetroStation
            {
                Id = "station_mid",
                Name = "中途站",
                Position = new MetroPosition { X = 50, Z = 0 },
                Lines = lineIds
            },
            new MetroStation
            {
                Id = "station_sports",
                Name = "体育西路",
                Position = new MetroPosition { X = 100, Z = 0 },
                Lines = lineIds
            }
        ],
        Lines = []
    };

    string[] colors = ["#00843D", "#00843D", "#005EB8", "#D71920"];
    for (int i = 0; i < lineSpecs.Length; i++)
    {
        ServiceLineSpec spec = lineSpecs[i];
        network.Lines.Add(new MetroLine
        {
            Id = spec.Id,
            Name = spec.Name,
            Color = colors[i % colors.Length],
            Mode = "metro",
            Stops = spec.Stops.ToList(),
            PathPoints = spec.PathPoints
        });
    }

    return new MetroExportDocument
    {
        City = new CityInfo { Name = "Service Family City" },
        Network = network
    };
}

static List<MetroPathPoint> GeneratePathPoints(int count, double zOffset)
{
    List<MetroPathPoint> points = [];
    for (int i = 0; i < count; i++)
    {
        double t = count <= 1 ? 0 : i / (double)(count - 1);
        points.Add(new MetroPathPoint { X = t * 100, Z = zOffset + Math.Sin(t * Math.PI) * 4 });
    }

    return points;
}

static SvgRenderOptions CreateCorridorTestOptions(bool enableOffset)
{
    return new SvgRenderOptions
    {
        UsePathPoints = true,
        EnableParallelCorridorOffset = enableOffset,
        PathPointSimplificationEnabled = false,
        Width = 900,
        Height = 520,
        Padding = 80,
        Margin = 80,
        LegendWidth = 160,
        LineWidth = 14
    };
}

static SvgRenderOptions CreateFamilyTestOptions()
{
    return new SvgRenderOptions
    {
        UsePathPoints = true,
        PathPointSimplificationEnabled = false,
        EnableServiceFamilyMerge = true,
        Width = 900,
        Height = 520,
        Padding = 80,
        Margin = 80,
        LegendWidth = 260,
        LineWidth = 14
    };
}

static SvgRenderOptions CreateAnchorTestOptions(
    SvgLayoutMode layoutMode = SvgLayoutMode.Geographic,
    double stationRouteAnchorMaxDistance = 120,
    double stationRouteAnchorMultiFamilyMaxSpread = 120)
{
    return new SvgRenderOptions
    {
        LayoutMode = layoutMode,
        UsePathPoints = true,
        PathPointSimplificationEnabled = false,
        EnableServiceFamilyMerge = true,
        EnableStationRouteAnchoring = true,
        StationRouteAnchorMaxDistance = stationRouteAnchorMaxDistance,
        StationRouteAnchorMultiFamilyMaxSpread = stationRouteAnchorMultiFamilyMaxSpread,
        Width = 800,
        Height = 500,
        Padding = 70,
        Margin = 70,
        LegendWidth = 160,
        LineWidth = 14
    };
}

static SvgRenderOptions CreateCompositeTestOptions(bool enableExpressCenterStripe = false)
{
    return new SvgRenderOptions
    {
        UsePathPoints = true,
        PathPointSimplificationEnabled = false,
        EnableServiceFamilyMerge = true,
        EnableSharedCorridorCompositeStroke = true,
        EnableExpressCenterStripe = enableExpressCenterStripe,
        Width = 900,
        Height = 520,
        Padding = 80,
        Margin = 80,
        LegendWidth = 260,
        LineWidth = 14
    };
}

static SvgRenderOptions CreateSchematicOverlapTestOptions(
    SvgLayoutMode layoutMode = SvgLayoutMode.SchematicMap,
    int width = 900,
    int height = 520,
    int legendWidth = 220,
    double minStationSpacing = 0,
    SvgMapStyle mapStyle = SvgMapStyle.Auto,
    LayoutOverrideDocument? layoutOverrides = null)
{
    return new SvgRenderOptions
    {
        LayoutMode = layoutMode,
        MapStyle = mapStyle,
        UsePathPoints = false,
        EnableServiceFamilyMerge = true,
        Width = width,
        Height = height,
        Padding = 80,
        Margin = 80,
        LegendWidth = legendWidth,
        GridSize = 40,
        LineWidth = 14,
        SchematicMinimumStationSpacing = minStationSpacing,
        LayoutOverrides = layoutOverrides
    };
}

static void GeometryCacheKeepsRepeatAndOverrideRendersIdentical()
{
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-branch.json");
    MetroLoadResult loadResult = MetroJsonLoader.LoadFromFile(samplePath);
    Assert(loadResult.Document is not null, "geometry cache: sample did not load a document.");
    MetroExportDocument document = loadResult.Document!;

    static SvgRenderOptions MakeOptions(LayoutOverrideDocument? overrides = null) => new()
    {
        LayoutMode = SvgLayoutMode.SchematicAnneal,
        Width = 3200,
        Height = 2000,
        LayoutOverrides = overrides
    };

    // Same renderer twice: the second render is a geometry-cache hit and must be
    // byte-identical, including the replayed layout warnings.
    MetroSvgRenderer renderer = new();
    SvgRenderResult first = renderer.Render(document, MakeOptions());
    SvgRenderResult second = renderer.Render(document, MakeOptions());
    Assert(string.Equals(first.Svg, second.Svg, StringComparison.Ordinal), "geometry cache: repeat render changed the SVG.");
    Assert(first.Warnings.SequenceEqual(second.Warnings, StringComparer.Ordinal), "geometry cache: repeat render changed the warnings.");

    // Overrides applied on top of a cache hit must match a fresh renderer that
    // computed the layout from scratch with the same overrides.
    string stationId = document.Network!.Lines![0].Stops![0];
    LayoutOverrideDocument overrides = new();
    overrides.Stations[stationId] = new StationLayoutOverride { Dx = 64, Dy = -32 };

    SvgRenderResult cachedOverride = renderer.Render(document, MakeOptions(overrides));
    SvgRenderResult freshOverride = new MetroSvgRenderer().Render(document, MakeOptions(overrides));
    Assert(string.Equals(cachedOverride.Svg, freshOverride.Svg, StringComparison.Ordinal), "geometry cache: cached-override render differs from a fresh render.");
    Assert(!string.Equals(cachedOverride.Svg, first.Svg, StringComparison.Ordinal), "geometry cache: station override had no visible effect.");
}

static void DesktopViewerAndModUseIndependentVersionTrains()
{
    string root = FindRepositoryRoot();
    XDocument props = XDocument.Load(Path.Combine(root, "Directory.Build.props"));
    string viewerVersion = props.Descendants("MetroDiagramViewerInformationalVersion").Single().Value;
    string modVersion = props.Descendants("MetroDiagramModInformationalVersion").Single().Value;

    Assert(viewerVersion == "v0.1.1", $"Viewer version source was '{viewerVersion}', expected v0.1.1.");
    Assert(modVersion == "v0.1.0", $"Mod version source was '{modVersion}', expected v0.1.0.");
    Assert(MetroDiagram.Core.MetroDiagramAppInfo.Version == viewerVersion, "Viewer app version does not match the Viewer version source.");

    string modProject = File.ReadAllText(Path.Combine(root, "CS2 Metro", "CS2 Metro.csproj"));
    string engineProject = File.ReadAllText(Path.Combine(root, "src", "MetroDiagram.Engine", "MetroDiagram.Engine.csproj"));
    string setting = File.ReadAllText(Path.Combine(root, "CS2 Metro", "Setting.cs"));
    XDocument publishConfiguration = XDocument.Load(Path.Combine(root, "CS2 Metro", "Properties", "PublishConfiguration.xml"));
    string longDescription = publishConfiguration.Root?.Element("LongDescription")?.Value ?? string.Empty;
    Assert(modProject.Contains("<Version>$(MetroDiagramModVersion)</Version>", StringComparison.Ordinal), "CS2 Mod project did not override the desktop version source.");
    Assert(engineProject.Contains("<Version>$(MetroDiagramModVersion)</Version>", StringComparison.Ordinal), "Portable Engine project did not stay on the Mod version source.");
    Assert(setting.Contains("public string InstalledVersion", StringComparison.Ordinal)
        && setting.Contains("get => VersionInfo.ReleaseVersion", StringComparison.Ordinal),
        "CS2 Options no longer displays the installed Mod version from the canonical version source.");
    Assert(setting.Contains("SettingsUIDisableByCondition(typeof(Setting), nameof(IsInstalledVersionReadOnly))", StringComparison.Ordinal),
        "CS2 Options installed-version field is no longer read-only.");
    Assert(setting.Contains("GetOptionLabelLocaleID(nameof(Setting.InstalledVersion))", StringComparison.Ordinal)
        && setting.Contains("已安装版本", StringComparison.Ordinal),
        "CS2 Options installed-version field is missing localized labels.");
    Assert(longDescription.Contains("中文简介", StringComparison.Ordinal)
        && longDescription.Contains("不会修改城市、线路或存档", StringComparison.Ordinal),
        "Paradox Mods long description no longer contains the Chinese safety and usage summary.");
}

static void ViewerPersistsFitWindowPreviewAndSaveFormatDefaults()
{
    string root = FindRepositoryRoot();
    string settings = File.ReadAllText(Path.Combine(root, "src", "MetroDiagram.Viewer", "ViewerSettings.cs"));
    string xaml = File.ReadAllText(Path.Combine(root, "src", "MetroDiagram.Viewer", "MainWindow.xaml"));
    string windowCode = File.ReadAllText(Path.Combine(root, "src", "MetroDiagram.Viewer", "MainWindow.xaml.cs"));

    Assert(settings.Contains("PreviewZoom { get; set; } = \"fit-page\"", StringComparison.Ordinal), "ViewerSettings no longer defaults to fit-window preview.");
    Assert(settings.Contains("SaveFormat { get; set; } = \"svg\"", StringComparison.Ordinal), "ViewerSettings no longer persists a stable default save format.");
    Assert(xaml.Contains("Tag=\"fit-page\" IsSelected=\"True\"", StringComparison.Ordinal), "Fit-window is not the selected Viewer preview option.");
    foreach (string format in new[] { "svg", "png", "pdf" })
    {
        Assert(xaml.Contains($"Tag=\"{format}\"", StringComparison.Ordinal), $"Viewer save format '{format}' is missing from the toolbar.");
    }

    Assert(windowCode.Contains("Math.min(pageWidth / Math.max(1, width), pageHeight / Math.max(1, height))", StringComparison.Ordinal), "Fit-window preview no longer constrains both dimensions.");
    Assert(windowCode.Contains("'transit-map-header'", StringComparison.Ordinal) && windowCode.Contains("'legend'", StringComparison.Ordinal), "Fit-window content bounds no longer include the complete map sheet.");
    Assert(windowCode.Contains("SaveFormat = ReadSelectedSaveFormat()", StringComparison.Ordinal), "Viewer save format is not persisted to settings.");
    Assert(windowCode.Contains("SelectComboBoxItem(SaveFormatComboBox, NormalizeSaveFormat(settings.SaveFormat))", StringComparison.Ordinal), "Viewer save format is not restored from settings.");
}

static void ViewerExportShipsBundledCjkFontResources()
{
    string[] resources = typeof(MetroDiagram.Export.BundledFonts).Assembly.GetManifestResourceNames();
    foreach (string expected in new[]
    {
        "MetroDiagram.Export.Assets.Fonts.NotoSansSC-Regular.otf",
        "MetroDiagram.Export.Assets.Fonts.NotoSansSC-Bold.otf",
        "MetroDiagram.Export.Assets.Fonts.OFL-LICENSE.txt"
    })
    {
        Assert(resources.Contains(expected, StringComparer.Ordinal), $"Bundled font resource '{expected}' is missing.");
        using Stream? stream = typeof(MetroDiagram.Export.BundledFonts).Assembly.GetManifestResourceStream(expected);
        Assert(stream is not null && stream.Length > 0, $"Bundled font resource '{expected}' is empty.");
    }
}

static void ViewerPngExportFallsBackToBundledCjkFonts()
{
    const string svg = """
        <svg xmlns="http://www.w3.org/2000/svg" width="640" height="180" viewBox="0 0 640 180">
          <rect width="640" height="180" fill="#ffffff" />
          <text x="36" y="104" font-family="Definitely Missing Font, Noto Sans SC, Arial, sans-serif" font-size="54" font-weight="700" fill="#17212b">地铁线路图 Metro Diagram</text>
        </svg>
        """;
    string path = Path.Combine(Path.GetTempPath(), $"metro-cjk-font-test-{Guid.NewGuid():N}.png");
    try
    {
        MetroDiagram.Export.SvgDocumentExporter.ExportPng(svg, path);
        using SkiaSharp.SKBitmap? bitmap = SkiaSharp.SKBitmap.Decode(path);
        Assert(bitmap is not null, "Bundled-font fallback PNG could not be decoded.");
        Assert(bitmap!.Width == 640 && bitmap.Height == 180, "Bundled-font fallback PNG changed the requested canvas size.");

        int darkPixels = 0;
        for (int y = 35; y < 125; y++)
        {
            for (int x = 20; x < 620; x++)
            {
                SkiaSharp.SKColor pixel = bitmap.GetPixel(x, y);
                if (pixel.Red < 180 || pixel.Green < 180 || pixel.Blue < 180)
                {
                    darkPixels++;
                }
            }
        }

        Assert(darkPixels > 1200, $"Bundled-font fallback rendered too little text ({darkPixels} dark pixels).");
    }
    finally
    {
        File.Delete(path);
    }
}

static void PngExportWritesDecodableImageAtSvgSize()
{
    RenderedSample rendered = LoadAndRenderSample("sample-metro-branch.json");
    System.Text.RegularExpressions.Match sizeMatch = System.Text.RegularExpressions.Regex.Match(
        rendered.Svg, "<svg\\b[^>]*\\bwidth=\"(\\d+)\"[^>]*\\bheight=\"(\\d+)\"");
    Assert(sizeMatch.Success, "PNG export test could not read the SVG pixel size.");
    int expectedWidth = int.Parse(sizeMatch.Groups[1].Value, CultureInfo.InvariantCulture);
    int expectedHeight = int.Parse(sizeMatch.Groups[2].Value, CultureInfo.InvariantCulture);

    string path = Path.Combine(Path.GetTempPath(), $"metro-png-test-{Guid.NewGuid():N}.png");
    try
    {
        MetroDiagram.Export.SvgDocumentExporter.ExportPng(rendered.Svg, path);
        byte[] bytes = File.ReadAllBytes(path);
        Assert(bytes.Length > 4096, "PNG export produced a suspiciously small file.");
        Assert(bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47, "PNG export did not write a PNG header.");
        using SkiaSharp.SKBitmap? bitmap = SkiaSharp.SKBitmap.Decode(path);
        Assert(bitmap is not null, "The exported PNG could not be decoded.");
        Assert(bitmap!.Width == expectedWidth && bitmap.Height == expectedHeight,
            $"Exported PNG is {bitmap.Width}x{bitmap.Height}, expected {expectedWidth}x{expectedHeight}.");
    }
    finally
    {
        File.Delete(path);
    }
}

static void PdfExportWritesVectorDocument()
{
    RenderedSample rendered = LoadAndRenderSample("sample-metro-branch.json");
    string path = Path.Combine(Path.GetTempPath(), $"metro-pdf-test-{Guid.NewGuid():N}.pdf");
    try
    {
        MetroDiagram.Export.SvgDocumentExporter.ExportPdf(rendered.Svg, path);
        byte[] bytes = File.ReadAllBytes(path);
        Assert(bytes.Length > 8192, "PDF export produced a suspiciously small file.");
        Assert(bytes[0] == (byte)'%' && bytes[1] == (byte)'P' && bytes[2] == (byte)'D' && bytes[3] == (byte)'F', "PDF export did not write a PDF header.");
    }
    finally
    {
        File.Delete(path);
    }
}

static RenderedSample LoadAndRenderSample(string fileName)
{
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", fileName);
    MetroLoadResult loadResult = MetroJsonLoader.LoadFromFile(samplePath);
    Assert(loadResult.Document is not null, $"{fileName}: sample did not load a document.");

    MetroExportDocument document = loadResult.Document!;
    SvgRenderResult renderResult = new MetroSvgRenderer().Render(document);
    XDocument xml = XDocument.Parse(renderResult.Svg);
    return new RenderedSample(document, loadResult, renderResult.Svg, xml);
}

static void AssertEveryRenderableLineHasRoute(MetroExportDocument document, IReadOnlyList<XElement> routes, string context)
{
    HashSet<string> routeLineIds = routes
        .Select(route => (string?)route.Attribute("data-line-id"))
        .Where(id => !string.IsNullOrWhiteSpace(id))
        .Select(id => id!)
        .ToHashSet(StringComparer.Ordinal);

    Dictionary<string, MetroStation> stationsById = (document.Network?.Stations ?? [])
        .Where(station => !string.IsNullOrWhiteSpace(station.Id) && station.Position is not null)
        .GroupBy(station => station.Id!, StringComparer.Ordinal)
        .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

    foreach (MetroLine line in document.Network?.Lines ?? [])
    {
        int validPositionedStops = (line.Stops ?? []).Count(stopId => stationsById.ContainsKey(stopId));
        if (validPositionedStops >= 2)
        {
            Assert(routeLineIds.Contains(line.Id!), $"{context}: renderable line '{line.Id}' did not produce a route polyline.");
        }
    }
}

static void AssertLegendDoesNotCoverRoutes(XDocument xml, IReadOnlyList<XElement> routes, string context)
{
    XElement? legend = xml
        .Descendants()
        .FirstOrDefault(element => element.Name.LocalName == "g" && (string?)element.Attribute("id") == "legend");

    if (legend is null || routes.Count == 0)
    {
        return;
    }

    XElement? legendTitle = legend
        .Descendants()
        .FirstOrDefault(element => element.Name.LocalName == "text" && element.Value == "Legend");
    double legendX = ReadDouble(legendTitle?.Attribute("x"));
    double maxRouteX = routes
        .SelectMany(route => SplitPoints((string?)route.RouteGeometryPoints()))
        .Select(point => point.X)
        .DefaultIfEmpty(0)
        .Max();

    Assert(maxRouteX <= legendX - 20, $"{context}: route geometry reached x={maxRouteX:0.###}, too close to legend at x={legendX:0.###}.");
}

static void InGameRouteCornersMatchTheDesktopRoundingBound()
{
    // The in-game renderer draws the same corner as the desktop one. It has to:
    // the in-game preview is what a player checks before exporting, and a corner
    // that looks different there makes the preview a liar.
    //
    // Same deviation bound as the desktop test, and for the same reason -- our
    // corners sit on stations, so a curve that falls too far from the vertex
    // leaves the station marker off the line.
    MetroSnapshotStation[] stations =
    [
        new MetroSnapshotStation("a", "Alpha", 0, 0, ["line_1"], false),
        new MetroSnapshotStation("b", "Bravo", 400, 0, ["line_1"], false),
        new MetroSnapshotStation("c", "Charlie", 700, 300, ["line_1"], false),
        new MetroSnapshotStation("d", "Delta", 700, 800, ["line_1"], false),
        new MetroSnapshotStation("e", "Echo", 300, 1200, ["line_1"], false)
    ];
    MetroNetworkSnapshot snapshot = new(
        "Corner City",
        "2026-08-02T00:00:00Z",
        stations,
        [new MetroSnapshotLine("line_1", "Line 1", "#1565C0", "metro", ["a", "b", "c", "d", "e"], [])]);

    PortableRenderOptions options = new() { LayoutMode = PortableLayoutMode.SchematicAnneal };
    XDocument xml = XDocument.Parse(new PortableMetroSvgRenderer().Render(snapshot, options).Svg);
    List<XElement> routes = xml.Descendants()
        .Where(element => (string?)element.Attribute("class") == "route")
        .ToList();

    Assert(routes.Count > 0, "In-game renderer drew no route.");
    foreach (XElement route in routes)
    {
        Assert(route.Name.LocalName == "path", "In-game route strokes must be <path> to carry rounded corners.");
    }

    int corners = 0;
    foreach (XElement route in routes)
    {
        foreach ((double X, double Y)[] corner in ReadPathCorners((string?)route.Attribute("d")))
        {
            corners++;
            (double X, double Y) start = corner[0];
            (double X, double Y) vertex = corner[1];
            (double X, double Y) end = corner[2];
            double offsetX = ((start.X - vertex.X) + (end.X - vertex.X)) / 4;
            double offsetY = ((start.Y - vertex.Y) + (end.Y - vertex.Y)) / 4;
            double deviation = Math.Sqrt((offsetX * offsetX) + (offsetY * offsetY));
            Assert(deviation <= options.RouteWidth / 2,
                $"An in-game rounded corner falls {deviation:F2} from its vertex, past the {options.RouteWidth / 2:F2} stroke half-width.");
        }
    }

    Assert(corners > 0, "No in-game corner was rounded.");

    // The curve must pass through the layout's own vertices, not replace them.
    XElement single = routes.Single();
    List<(double X, double Y)> drawn = SplitPoints(single.RouteLayoutPoints()).ToList();
    Assert(drawn.Count == stations.Length,
        $"Rounding changed the route's vertex count: {drawn.Count} instead of {stations.Length}.");

    // Rounding off has to restore the exact element that has already shipped
    // in-game, not just a straightened <path>: CS2's Gameface browser renders an
    // SVG construct it cannot parse as nothing, so this flag is the way back.
    XDocument straight = XDocument.Parse(new PortableMetroSvgRenderer().Render(
        snapshot,
        new PortableRenderOptions { LayoutMode = PortableLayoutMode.SchematicAnneal, RoundRouteCorners = false }).Svg);
    Assert(!straight.ToString().Contains(" Q ", StringComparison.Ordinal),
        "RoundRouteCorners = false still emitted curve commands.");
    List<XElement> straightRoutes = straight.Descendants()
        .Where(element => (string?)element.Attribute("class") == "route")
        .ToList();
    Assert(straightRoutes.Count > 0 && straightRoutes.All(element => element.Name.LocalName == "polyline"),
        "RoundRouteCorners = false must emit <polyline points>, the element the in-game panel is known to render.");
    Assert(straightRoutes.All(element => element.Attribute("points") is not null),
        "The unrounded in-game route lost its points attribute.");
}

static void RouteCornersRoundWithoutDetachingStationMarkers()
{
    // Route strokes are <path> with geometric corner rounding, not <polyline>
    // leaning on stroke-linejoin (whose radius is only half the stroke width).
    //
    // The constraint that makes this safe for us is the deviation bound. rmp can
    // cut a corner as deeply as it likes because its corners usually sit on
    // invisible Virtual nodes; ours sit on stations, and a corner cut too deep
    // leaves the station marker hanging off the side of the line. So the curve is
    // never allowed to fall further from the original vertex than half the stroke
    // width -- that, not the radius, is what this test pins.
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-large-network.json");
    MetroExportDocument document = MetroJsonLoader.LoadFromFile(samplePath).Document!;

    SvgRenderResult rounded = new MetroSvgRenderer().Render(
        document, new SvgRenderOptions { LayoutMode = SvgLayoutMode.SchematicAnneal });
    XDocument xml = XDocument.Parse(rounded.Svg);

    IReadOnlyList<XElement> routes = GetRouteElements(xml);
    Assert(routes.Count > 0, "No route strokes were rendered.");
    foreach (XElement route in routes)
    {
        Assert(route.Name.LocalName == "path", "Route strokes must be <path> to carry rounded corners.");
        Assert(!string.IsNullOrWhiteSpace((string?)route.Attribute("d")), "Route path has no d attribute.");
        Assert(!string.IsNullOrWhiteSpace((string?)route.Attribute("data-points")),
            "Route path dropped data-points; the Viewer's bend editing reads it.");
    }

    double strokeWidth = ReadRouteStrokeWidth(rounded.Svg);
    int corners = 0;
    foreach (XElement route in routes)
    {
        foreach ((double X, double Y)[] corner in ReadPathCorners((string?)route.Attribute("d")))
        {
            corners++;

            // Quadratic bridge: the midpoint sits at (start + 2*vertex + end)/4,
            // so its offset from the vertex is |(start - vertex) + (end - vertex)|/4.
            (double X, double Y) start = corner[0];
            (double X, double Y) vertex = corner[1];
            (double X, double Y) end = corner[2];
            double offsetX = ((start.X - vertex.X) + (end.X - vertex.X)) / 4;
            double offsetY = ((start.Y - vertex.Y) + (end.Y - vertex.Y)) / 4;
            double deviation = Math.Sqrt((offsetX * offsetX) + (offsetY * offsetY));
            Assert(deviation <= strokeWidth / 2,
                $"A rounded corner falls {deviation:F2} from its vertex, past the {strokeWidth / 2:F2} stroke half-width, so a station marker there would come off the line.");
        }
    }

    Assert(corners > 0, "No corner was rounded; the routes are still drawn as straight two-point joins.");

    // Every layer drawn along one route -- base stroke, express stripe, shared
    // corridor bands -- has to reuse one curve, or they separate at the corners.
    foreach (IGrouping<string, XElement> family in xml
        .Descendants()
        .Where(element => element.Name.LocalName == "path" && element.Attribute("data-line-id") is not null)
        .GroupBy(element => (string?)element.Attribute("data-line-id") + "|" + (string?)element.Attribute("data-route-part-index")))
    {
        Assert(family.Select(element => (string?)element.Attribute("d")).Distinct(StringComparer.Ordinal).Count() == 1,
            $"Layers of route '{family.Key}' were drawn along different curves.");
    }

    // With rounding off the path is the polyline it replaced.
    SvgRenderResult straight = new MetroSvgRenderer().Render(
        document, new SvgRenderOptions { LayoutMode = SvgLayoutMode.SchematicAnneal, EnableRouteCornerRounding = false });
    Assert(!straight.Svg.Contains(" Q ", StringComparison.Ordinal),
        "EnableRouteCornerRounding = false still emitted curve commands.");
}

static double ReadRouteStrokeWidth(string svg)
{
    System.Text.RegularExpressions.Match match = System.Text.RegularExpressions.Regex.Match(svg, @"\.route\s*\{[^}]*stroke-width:\s*([0-9.]+)");
    Assert(match.Success, "Could not read the route stroke width from the stylesheet.");
    return double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
}

/// <summary>
/// Yields (curve start, corner vertex, curve end) for every "L x,y Q vx,vy ex,ey"
/// bridge in a route path.
/// </summary>
static IEnumerable<(double X, double Y)[]> ReadPathCorners(string? pathData)
{
    if (string.IsNullOrWhiteSpace(pathData))
    {
        yield break;
    }

    string[] tokens = pathData.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    (double X, double Y) previous = default;
    for (int i = 0; i < tokens.Length; i++)
    {
        if (tokens[i] is "M" or "L")
        {
            previous = ParsePathPoint(tokens[i + 1]);
            i++;
        }
        else if (tokens[i] == "Q")
        {
            (double X, double Y) vertex = ParsePathPoint(tokens[i + 1]);
            (double X, double Y) end = ParsePathPoint(tokens[i + 2]);
            yield return [previous, vertex, end];
            previous = end;
            i += 2;
        }
    }
}

static (double X, double Y) ParsePathPoint(string token)
{
    string[] parts = token.Split(',');
    Assert(parts.Length == 2, $"Malformed path coordinate '{token}'.");
    return (double.Parse(parts[0], CultureInfo.InvariantCulture), double.Parse(parts[1], CultureInfo.InvariantCulture));
}

static void OctilinearSnapPutsRunsExactlyOnAHeading()
{
    // The annealer optimises octilinearity as one term among several, so it lands
    // near the eight headings rather than on them -- 65% of drawn segments within
    // a degree, measured over 22 real networks. A reader does not see "65%
    // aligned", they see a set of arbitrary angles, and corner rounding cannot fix
    // it because rounding smooths the joint, not the direction.
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-large-network.json");
    MetroExportDocument document = MetroJsonLoader.LoadFromFile(samplePath).Document!;

    double snapped = MeasureExactlyOnHeading(new MetroSvgRenderer().Render(
        document, new SvgRenderOptions { LayoutMode = SvgLayoutMode.SchematicBeta }));
    double asAnnealed = MeasureExactlyOnHeading(new MetroSvgRenderer().Render(
        document, new SvgRenderOptions { LayoutMode = SvgLayoutMode.SchematicBeta, EnableOctilinearSnap = false }));

    Assert(asAnnealed < 99, $"The annealer already reaches {asAnnealed:F1}% on-heading; this test proves nothing.");
    Assert(snapped > 95, $"Only {snapped:F1}% of segments are exactly on a heading after the snap.");
    Assert(snapped > asAnnealed + 5,
        $"On-heading share moved {asAnnealed:F1}% -> {snapped:F1}%; the snap is not doing its job.");
}

static void CorridorLanesStopLinesDrawingOverEachOther()
{
    // Snapping turns "nearly parallel" into "exactly collinear", so two lines that
    // used to merely crowd each other end up one on top of the other -- 26% of
    // stroke length on 肇庆 before lanes were assigned. The existing parallel pass
    // cannot catch it: that one pairs lines edge by edge, and these lines share a
    // grid line while calling at different stops.
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-large-network.json");
    MetroExportDocument document = MetroJsonLoader.LoadFromFile(samplePath).Document!;

    SvgRenderResult result = new MetroSvgRenderer().Render(
        document, new SvgRenderOptions { LayoutMode = SvgLayoutMode.SchematicBeta });
    XDocument xml = XDocument.Parse(result.Svg);

    double stroke = ReadRouteStrokeWidth(result.Svg);
    List<(string Family, (double X, double Y) A, (double X, double Y) B)> segments = [];
    foreach (XElement route in GetRouteElements(xml))
    {
        string family = (string?)route.Attribute("data-display-family-key") ?? "?";
        List<(double X, double Y)> points = SplitPoints((string?)route.RouteGeometryPoints()).ToList();
        for (int i = 1; i < points.Count; i++)
        {
            if (Distance(points[i - 1], points[i]) >= 4)
            {
                segments.Add((family, points[i - 1], points[i]));
            }
        }
    }

    double overlapping = 0;
    double total = segments.Sum(segment => Distance(segment.A, segment.B));
    foreach ((string family, (double X, double Y) a, (double X, double Y) b) in segments)
    {
        foreach ((string otherFamily, (double X, double Y) c, (double X, double Y) d) in segments)
        {
            if (family == otherFamily)
            {
                continue;
            }

            overlapping += CollinearOverlap(a, b, c, d, stroke * 0.95);
        }
    }

    // Halved because every overlapping pair is counted from both sides.
    double share = total > 0 ? 100 * overlapping / 2 / total : 0;
    Assert(share < 8, $"{share:F1}% of stroke length has two different lines drawn on top of each other.");
}

static void OctilinearSnapNeverPutsTwoStationsOnOneSpot()
{
    // Three short lines round a triangle. Their bearings, 20, 35 and 27 degrees,
    // round to east, north-east and north-east, and the only triangle with those
    // sides has 0 and 1 on the same spot. Fifteen of the 29 real networks had
    // stations vanish under each other this way.
    MapPoint[] positions = [new(0, 0), new(94, 34), new(176, 91)];
    IReadOnlyList<IReadOnlyList<int>> routes = [[0, 1], [1, 2], [0, 2]];
    OctilinearSnapResult result = OctilinearSnap.Apply(positions, routes, 15);

    for (int i = 0; i < 3; i++)
    {
        for (int j = i + 1; j < 3; j++)
        {
            double gap = Math.Sqrt(Math.Pow(result.Positions[i].X - result.Positions[j].X, 2) + Math.Pow(result.Positions[i].Y - result.Positions[j].Y, 2));
            Assert(gap > 15, $"Stations {i} and {j} ended up {gap:F1} apart; their markers are 15 wide.");
        }
    }

    Assert(result.TurnedEdgeCount > 0, "Nothing had to give way, so this triangle no longer tests anything.");
}

/// <summary>Lanes for hand-made lines, with a 10-wide stroke, 14 between lanes and 16-wide markers.</summary>
static CorridorLaneLayout ArrangeTestLanes(params (string Lane, (double X, double Y)[] Points)[] lines)
{
    return CorridorLanes.Arrange(
        lines.Select(line => new LaneRoute(line.Lane, line.Points.Select(point => new MapPoint(point.X, point.Y)).ToList())).ToList(),
        10,
        14,
        16,
        keepStopsOffCorners: true);
}

static double DistanceToSegment((double X, double Y) point, (double X, double Y) a, (double X, double Y) b)
{
    double dx = b.X - a.X;
    double dy = b.Y - a.Y;
    double square = (dx * dx) + (dy * dy);
    double along = square < 1e-9 ? 0 : Math.Clamp((((point.X - a.X) * dx) + ((point.Y - a.Y) * dy)) / square, 0, 1);
    return Distance(point, (a.X + (dx * along), a.Y + (dy * along)));
}

static void CorridorLanesSeparateLinesOnlyWhereTheyRunTogether()
{
    // Red and blue share 0-400 on one grid line; green has 500-900 to itself.
    // Red and its own branch are one service to the reader and stay one line.
    CorridorLaneLayout lanes = ArrangeTestLanes(
        ("red", [(0, 0), (200, 0), (400, 0)]),
        ("blue", [(0, 0), (400, 0)]),
        ("red", [(200, 0), (400, 0), (400, 300)]),
        ("green", [(500, 0), (900, 0)]));

    double Height(int route, int point) => lanes.Routes[route][point].Y;
    Assert(Math.Abs(Math.Abs(Height(0, 0) - Height(1, 0)) - 14) < 0.01, $"Red and blue are {Math.Abs(Height(0, 0) - Height(1, 0)):F1} apart, not one lane.");
    Assert(Math.Abs(Height(0, 0) + Height(1, 0)) < 0.01, "Two lines did not share the move equally.");
    Assert(Math.Abs(Height(2, 0) - Height(0, 0)) < 0.01, "A line and its same-colour branch were given separate lanes.");
    Assert(Height(3, 0) == 0 && Height(3, 1) == 0, "A line with the track to itself was moved.");

    // The stop only red serves follows red off the shared centreline. Its
    // interchanges sit between the two.
    Assert(Math.Abs(lanes.Stations[new MapPoint(200, 0)].Center.Y - Height(0, 1)) < 0.01, "A plain stop was left beside its line.");
    Assert(Math.Abs(lanes.Stations[new MapPoint(0, 0)].Center.Y) < 0.01, "An interchange is not centred on its lines.");
}

static void CorridorLanesOrderLinesByWhereTheyTurnOff()
{
    // Both lines run the same track and part at the end, one up, one down.
    // Whichever way they are listed and named, the one going up belongs on top.
    foreach ((string up, string down) in new[] { ("a", "b"), ("b", "a") })
    {
        CorridorLaneLayout lanes = ArrangeTestLanes(
            (up, [(0, 0), (200, 0), (400, 0), (400, -200)]),
            (down, [(0, 0), (200, 0), (400, 0), (400, 200)]));
        Assert(lanes.Routes[0][0].Y < lanes.Routes[1][0].Y, $"Line {up} turns up but was put below, so the two cross to part.");
    }

    // The same through a bend they take together.
    CorridorLaneLayout bent = ArrangeTestLanes(
        ("a", [(0, 0), (200, 0), (200, 200), (400, 200)]),
        ("b", [(0, 0), (200, 0), (200, 200), (0, 200)]));
    for (int i = 0; i + 1 < bent.Routes[0].Count; i++)
    {
        for (int j = 0; j + 1 < bent.Routes[1].Count; j++)
        {
            Assert(!SegmentsCross(bent.Routes[0][i], bent.Routes[0][i + 1], bent.Routes[1][j], bent.Routes[1][j + 1]),
                "Two lines that part on opposite sides after a shared bend cross each other.");
        }
    }
}

static bool SegmentsCross(MapPoint a, MapPoint b, MapPoint c, MapPoint d)
{
    static double Side(MapPoint a, MapPoint b, MapPoint p) => ((b.X - a.X) * (p.Y - a.Y)) - ((b.Y - a.Y) * (p.X - a.X));
    return Side(a, b, c) * Side(a, b, d) < -1e-6 && Side(c, d, a) * Side(c, d, b) < -1e-6;
}

static void ALineThatTurnsBackLeavesNoStubPastTheStation()
{
    // Red reverses at 200 while blue runs through. The lane used to be applied
    // along each edge's own direction, which flips at a reversal, and the line
    // overshot the station by the whole width of the corridor.
    CorridorLaneLayout lanes = ArrangeTestLanes(
        ("red", [(400, 0), (200, 0), (400, 0), (400, 200)]),
        ("blue", [(0, 0), (200, 0), (400, 0), (600, 0)]));
    double leftmost = lanes.Routes[0].Min(point => point.X);
    Assert(leftmost > 199.9, $"The line runs on to {leftmost:F1}, past the station it turns back at.");
}

static void PlainStopsSlideOffCornersAndInterchangesDoNot()
{
    CorridorLaneLayout plain = ArrangeTestLanes(("red", [(0, 0), (200, 0), (200, 300)]));
    MapPoint stop = plain.Stations[new MapPoint(200, 0)].Center;
    Assert(plain.Routes[0].Any(point => point.X == 200 && point.Y == 0), "The line itself changed; only the marker should move.");
    Assert(stop.X == 200 && stop.Y > 10, $"The stop is still in the corner, at {stop.X:F1},{stop.Y:F1}.");
    Assert(plain.Routes[0].Contains(stop), "The Viewer finds stations on a line by its vertices, and this one is missing.");

    CorridorLaneLayout interchange = ArrangeTestLanes(
        ("red", [(0, 0), (200, 0), (200, 300)]),
        ("blue", [(200, -300), (200, 0), (500, 0)]));
    MapPoint shared = interchange.Stations[new MapPoint(200, 0)].Center;
    Assert(shared.X == 200 && shared.Y == 0, "An interchange was moved off one of its lines.");

    // Two lines of one colour that both end here. It looks like a corner, but
    // sliding the marker along one leaves the end of the other behind.
    CorridorLaneLayout terminus = ArrangeTestLanes(
        ("red", [(0, 0), (200, 0)]),
        ("red", [(200, 300), (200, 0)]));
    StationMarker meeting = terminus.Stations[new MapPoint(200, 0)];
    Assert(meeting.Center.X == 200 && meeting.Center.Y == 0 && !meeting.NeedsSpan(8, 10),
        "Where two lines end, the marker slid away from one of them and was stretched to reach back.");

    // No room: another station stands where the stop would go, on both sides.
    CorridorLaneLayout crowded = ArrangeTestLanes(
        ("red", [(180, 0), (200, 0), (200, 20)]));
    Assert(crowded.Stations[new MapPoint(200, 0)].Center.Equals(new MapPoint(200, 0)), "A stop slid into its neighbour.");
}

static void ALoopLineClosesAtTheStationItStartsFrom()
{
    // Once with room to slide each way round, once on its own and once with a
    // neighbour pushing it into a lane.
    foreach (double width in new[] { 200.0, 400.0 })
    {
        (string, (double, double)[]) loop = ("red", [(0, 0), (width, 0), (width, 300), (0, 300), (0, 0)]);
        foreach (CorridorLaneLayout lanes in new[]
        {
            ArrangeTestLanes(loop),
            ArrangeTestLanes(loop, ("blue", [(-200, 0), (width + 200, 0)]))
        })
        {
            IReadOnlyList<MapPoint> path = lanes.Routes[0];
            MapPoint station = lanes.Stations[new MapPoint(0, 0)].Center;
            Assert(path[0].Equals(path[path.Count - 1]), $"The loop starts at {path[0].X:F1},{path[0].Y:F1} and ends at {path[path.Count - 1].X:F1},{path[path.Count - 1].Y:F1}.");
            Assert(Math.Abs(path[0].X - station.X) + Math.Abs(path[0].Y - station.Y) < 0.01, "The loop does not close at its station.");
        }
    }
}

/// <summary>Places 60x16 names round 12-wide stations, with 10-wide lines, and returns the slot names.</summary>
static string[] PlaceTestNames(
    (double X, double Y)[] stations,
    int[][] lines,
    (double X, double Y)[][] paths,
    bool mayHide = false)
{
    List<LabelledStation> labelled = stations.Select(station =>
    {
        MapPoint center = new(station.X, station.Y);
        return new LabelledStation(center, 6, 6, StationLabels.SlotsAround(center, 6, 6, 60, 16, 6), mayHide);
    }).ToList();
    return StationLabels.Place(
            labelled,
            lines,
            paths.Select(path => (IReadOnlyList<MapPoint>)path.Select(point => new MapPoint(point.X, point.Y)).ToList()).ToList(),
            10,
            new LabelBox(-1000, -1000, 2000, 2000))
        .Select((slot, i) => slot == StationLabels.Hidden ? "hidden" : labelled[i].Slots[slot].Name)
        .ToArray();
}

static void ALinesNamesStayOnOneSideOfIt()
{
    // A line running down the sheet, with another alongside the first two stops.
    // Those two have to go left. Taken one at a time the rest would go right,
    // which is where a name goes when nothing is in the way.
    (double X, double Y)[] stops = Enumerable.Range(0, 6).Select(i => (0.0, i * 80.0)).ToArray();
    string[] placed = PlaceTestNames(stops, [[0, 1, 2, 3, 4, 5]], [stops, [(40, -60), (40, 120), (400, 120)]]);
    Assert(placed.All(slot => slot == "left"), $"The names wander across their line: {string.Join(", ", placed)}.");

    // "Side" follows the line. Along a diagonal, straight beside it will do.
    (double X, double Y)[] diagonal = Enumerable.Range(0, 5).Select(i => (i * 70.0, i * 70.0)).ToArray();
    string[] slanted = PlaceTestNames(diagonal, [[0, 1, 2, 3, 4]], [diagonal]);
    Assert(slanted.Distinct().Count() == 1, $"Names along a clear diagonal do not line up: {string.Join(", ", slanted)}.");
}

static void ANameIsNotPutAcrossAnotherLineFromItsStation()
{
    // The first stop has another line close on its right; the others have one on
    // their left. Keeping every name on the right would mean putting the first beyond
    // the line next door, where it reads as one of that line's stops.
    (double X, double Y)[] stops = [(0, 0), (0, 80), (0, 160)];
    string[] placed = PlaceTestNames(stops, [[0, 1, 2]], [stops, [(14, -100), (14, 30)], [(-40, 60), (-40, 200)]]);
    Assert(placed[1].Contains("right"), $"The second name is not held to the right, so this tests nothing: {placed[1]}.");
    Assert(placed[0].Contains("left"), $"A name was put on the far side of the line next door: {placed[0]}.");
}

static void NamesAreLeftOutOnlyWhenTheyCannotBeRead()
{
    // Lines on every side: every place a name could go has one behind it. It can
    // still be read there, so it stays.
    (double X, double Y)[][] grid = Enumerable.Range(-12, 25)
        .SelectMany(i => new (double X, double Y)[][] { [(-200, i * 12), (200, i * 12)], [(i * 12, -200), (i * 12, 200)] })
        .ToArray();
    Assert(PlaceTestNames([(0, 0)], [[0]], grid, mayHide: true)[0] != "hidden", "A name was left out because of the lines behind it.");

    // Forty stations in a tight block. There is not room for forty names, and the
    // ones that may not be left out have to stay regardless.
    (double X, double Y)[] block = Enumerable.Range(0, 40).Select(i => ((i % 8) * 20.0, (i / 8) * 20.0)).ToArray();
    int[] order = Enumerable.Range(0, 40).ToArray();
    Assert(PlaceTestNames(block, [order], [block], mayHide: true).Contains("hidden"), "Forty names were piled into the space of a few.");
    Assert(!PlaceTestNames(block, [order], [block]).Contains("hidden"), "A name that has to be shown was left out.");
}

static void ALabelSideTheUserPickedIsKept()
{
    MetroExportDocument document = MetroJsonLoader.LoadFromFile(
        Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-large-network.json")).Document!;
    foreach (string side in new[] { "left", "right", "top", "bottom" })
    {
        LayoutOverrideDocument overrides = new();
        overrides.Labels["large_central"] = new LabelLayoutOverride { Position = side };
        XDocument xml = XDocument.Parse(new MetroSvgRenderer().Render(
            document, new SvgRenderOptions { LayoutMode = SvgLayoutMode.SchematicBeta, LayoutOverrides = overrides }).Svg);
        string? drawn = (string?)xml.Descendants()
            .Single(element => (string?)element.Attribute("class") == "station-label"
                && (string?)element.Attribute("data-station-id") == "large_central")
            .Attribute("data-label-position");
        Assert(drawn == side, $"The user put the name on the {side} and it was drawn {drawn}.");
        AssertNamesAreReadable(xml, $"beta with one name fixed on the {side}", stationsToo: false);
    }
}

/// <summary>No name covers another name, nor a station unless the user put it there.</summary>
static void AssertNamesAreReadable(XDocument xml, string context, bool stationsToo = true)
{
    double Number(XElement element, string attribute) => double.Parse((string)element.Attribute(attribute)!, CultureInfo.InvariantCulture);
    System.Text.RegularExpressions.Match styled = System.Text.RegularExpressions.Regex.Match(
        xml.ToString(), @"\.station-label\s*\{\s*font:\s*600\s*([0-9.]+)px");
    List<(string Text, double Left, double Top, double Right, double Bottom)> names = xml.Descendants()
        .Where(element => (string?)element.Attribute("class") == "station-label")
        .Select(element =>
        {
            double size = styled.Success ? double.Parse(styled.Groups[1].Value, CultureInfo.InvariantCulture) : Number(element, "font-size");
            double width = element.Value.Sum(character => character > 127 ? 1.0 : 0.55) * size;
            double x = Number(element, "x");
            double left = (string?)element.Attribute("text-anchor") switch { "middle" => x - (width / 2), "end" => x - width, _ => x };
            return (element.Value, left, Number(element, "y") - (size * 0.8), left + width, Number(element, "y"));
        })
        .ToList();
    for (int i = 0; i < names.Count; i++)
    {
        for (int j = i + 1; j < names.Count; j++)
        {
            Assert(Math.Min(names[i].Right, names[j].Right) - Math.Max(names[i].Left, names[j].Left) < 1
                || Math.Min(names[i].Bottom, names[j].Bottom) - Math.Max(names[i].Top, names[j].Top) < 1,
                $"{context}: '{names[i].Text}' and '{names[j].Text}' are drawn over each other.");
        }
    }

    foreach (XElement station in xml.Descendants().Where(element => stationsToo && element.Name.LocalName == "circle"
        && ((string?)element.Attribute("class") ?? "").Split(' ').Contains("station")
        && element.Attribute("data-station-id") is not null))
    {
        foreach ((string text, double left, double top, double right, double bottom) in names)
        {
            double dx = Math.Max(0, Math.Max(left - Number(station, "cx"), Number(station, "cx") - right));
            double dy = Math.Max(0, Math.Max(top - Number(station, "cy"), Number(station, "cy") - bottom));
            Assert(Math.Sqrt((dx * dx) + (dy * dy)) > Number(station, "r") - 1,
                $"{context}: '{text}' covers the station {(string?)station.Attribute("data-station-id")}.");
        }
    }
}

static void BothRenderersKeepNamesReadable()
{
    foreach (string sample in new[] { "sample-metro-large-network", "sample-metro-branch", "sample-metro-interchange", "sample-metro-loop" })
    {
        MetroExportDocument document = MetroJsonLoader.LoadFromFile(
            Path.Combine(FindRepositoryRoot(), "samples", sample + ".json")).Document!;
        AssertNamesAreReadable(XDocument.Parse(new MetroSvgRenderer().Render(
            document, new SvgRenderOptions { LayoutMode = SvgLayoutMode.SchematicBeta }).Svg), $"{sample}, desktop");
        AssertNamesAreReadable(XDocument.Parse(new PortableMetroSvgRenderer().Render(
            MetroNetworkSnapshotAdapter.FromDocument(document), PortableRenderProfiles.CreateInGameSchematic(true, false)).Svg), $"{sample}, in-game");
    }
}

static void BothRenderersKeepEveryLineOnEveryStationItServes()
{
    foreach (string sample in new[] { "sample-metro-large-network", "sample-metro-branch", "sample-metro-interchange", "sample-metro-loop" })
    {
        MetroExportDocument document = MetroJsonLoader.LoadFromFile(
            Path.Combine(FindRepositoryRoot(), "samples", sample + ".json")).Document!;
        Dictionary<string, MetroLine> lines = document.Network!.Lines!.ToDictionary(line => line.Id!);
        string desktop = new MetroSvgRenderer().Render(
            document, new SvgRenderOptions { LayoutMode = SvgLayoutMode.SchematicBeta }).Svg;
        string game = new PortableMetroSvgRenderer().Render(
            MetroNetworkSnapshotAdapter.FromDocument(document), PortableRenderProfiles.CreateInGameSchematic(true, false)).Svg;

        foreach ((string surface, string svg) in new[] { ("desktop", desktop), ("in-game", game) })
        {
            XDocument xml = XDocument.Parse(svg);
            Dictionary<string, (double X, double Y, double R)> stations = xml.Descendants()
                .Where(element => element.Name.LocalName == "circle"
                    && ((string?)element.Attribute("class") ?? "").Split(' ').Contains("station")
                    && element.Attribute("data-station-id") is not null)
                .ToDictionary(element => (string)element.Attribute("data-station-id")!, element => (
                    double.Parse((string)element.Attribute("cx")!, CultureInfo.InvariantCulture),
                    double.Parse((string)element.Attribute("cy")!, CultureInfo.InvariantCulture),
                    double.Parse((string)element.Attribute("r")!, CultureInfo.InvariantCulture)));

            foreach ((string id, (double X, double Y, double R) station) in stations)
            {
                foreach ((string otherId, (double X, double Y, double R) other) in stations)
                {
                    Assert(id == otherId || Distance((station.X, station.Y), (other.X, other.Y)) >= station.R + other.R,
                        $"{sample}, {surface}: stations {id} and {otherId} are drawn on top of each other.");
                }
            }

            foreach (XElement route in GetRouteElements(xml))
            {
                List<(double X, double Y)> path = SplitPoints(route.RouteLayoutPoints()).ToList();
                foreach (string stop in lines[(string)route.Attribute("data-line-id")!].Stops!.Where(stations.ContainsKey))
                {
                    (double X, double Y, double R) station = stations[stop];
                    double gap = Enumerable.Range(0, path.Count - 1)
                        .Min(i => DistanceToSegment((station.X, station.Y), path[i], path[i + 1]));
                    Assert(gap <= station.R + 5, $"{sample}, {surface}: a line passes {gap:F1} from {stop}, where it stops.");
                }
            }
        }
    }
}

static void InGameCorridorLanesShipWithTheSnapThatNeedsThem()
{
    // The in-game profile turns the octilinear snap on, and snapping is what
    // turns "nearly parallel" into "exactly collinear": two lines land on one
    // grid line and one is drawn underneath the other. The desktop never saw
    // this because the snap and the lanes landed together. The engine took the
    // snap alone, and the profile switched it on two commits before the 0.1.0
    // release -- measured over the real corpus, that doubled 37.5% of stroke
    // length on 安岭市 and 37.6% on 肇庆.
    //
    // This test exists so the two can never be separated again: it fails if the
    // snap is ever on while the lanes are not doing their job.
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-large-network.json");
    MetroNetworkSnapshot snapshot = MetroNetworkSnapshotAdapter.FromDocument(
        MetroJsonLoader.LoadFromFile(samplePath).Document!);

    double withSnap = PortableCollinearOverlapShare(snapshot, true);
    double onHeading = PortableExactlyOnHeadingShare(snapshot, true);

    // Collinearity is only possible once the layout is on the grid, so a render
    // that is not snapped cannot fail the overlap check for the right reason.
    Assert(onHeading > 90,
        $"Only {onHeading:F1}% of in-game segments are on a compass heading, so the snap is not running and this "
        + "test cannot see the collinearity it exists to catch.");
    Assert(withSnap < 2,
        $"{withSnap:F1}% of in-game stroke length has two different lines drawn along the same centreline. "
        + "The snap is on; the corridor lanes that answer it are not working.");
}

/// <summary>
/// Share of in-game stroke length drawn over another line. Keyed on the stroke
/// colour rather than the family, because a line and its same-colour branch
/// ride one lane by design -- it is two different colours sharing a centreline
/// that reads as a mistake.
/// </summary>
static double PortableCollinearOverlapShare(MetroNetworkSnapshot snapshot, bool snapToOctilinearGrid)
{
    PortableRenderOptions options = PortableRenderProfiles.CreateInGameSchematic(true, false);
    options.SnapToOctilinearGrid = snapToOctilinearGrid;
    XDocument xml = XDocument.Parse(new PortableMetroSvgRenderer().Render(snapshot, options).Svg);

    List<(string Lane, (double X, double Y) A, (double X, double Y) B)> segments = [];
    double stroke = 0;
    foreach (XElement route in GetRouteElements(xml))
    {
        string lane = ((string?)route.Attribute("stroke") ?? "?").ToUpperInvariant();
        stroke = Math.Max(stroke, double.Parse(
            (string?)route.Attribute("stroke-width") ?? "0", CultureInfo.InvariantCulture));
        List<(double X, double Y)> points = SplitPoints(route.RouteLayoutPoints()).ToList();
        for (int i = 1; i < points.Count; i++)
        {
            if (Distance(points[i - 1], points[i]) >= 4)
            {
                segments.Add((lane, points[i - 1], points[i]));
            }
        }
    }

    Assert(stroke > 0, "Could not read the in-game route stroke width.");

    double overlapping = 0;
    double total = segments.Sum(segment => Distance(segment.A, segment.B));
    foreach ((string lane, (double X, double Y) a, (double X, double Y) b) in segments)
    {
        foreach ((string otherLane, (double X, double Y) c, (double X, double Y) d) in segments)
        {
            if (lane == otherLane)
            {
                continue;
            }

            overlapping += CollinearOverlap(a, b, c, d, stroke * 0.95);
        }
    }

    // Halved because every overlapping pair is counted from both sides.
    return total > 0 ? 100 * overlapping / 2 / total : 0;
}

/// <summary>Share of in-game drawn segments within a degree of a 45-degree multiple.</summary>
static double PortableExactlyOnHeadingShare(MetroNetworkSnapshot snapshot, bool snapToOctilinearGrid)
{
    PortableRenderOptions options = PortableRenderProfiles.CreateInGameSchematic(true, false);
    options.SnapToOctilinearGrid = snapToOctilinearGrid;
    XDocument xml = XDocument.Parse(new PortableMetroSvgRenderer().Render(snapshot, options).Svg);

    int total = 0;
    int aligned = 0;
    foreach (XElement route in GetRouteElements(xml))
    {
        List<(double X, double Y)> points = SplitPoints(route.RouteLayoutPoints()).ToList();
        for (int i = 1; i < points.Count; i++)
        {
            if (Distance(points[i - 1], points[i]) < 4)
            {
                continue;
            }

            double degrees = Math.Atan2(points[i].Y - points[i - 1].Y, points[i].X - points[i - 1].X) * 180 / Math.PI;
            double offGrid = Math.Abs(((degrees % 45) + 45) % 45);
            total++;
            if (Math.Min(offGrid, 45 - offGrid) <= 1)
            {
                aligned++;
            }
        }
    }

    return total > 0 ? 100.0 * aligned / total : 0;
}

static void RenamingAStationChangesItsLabelAndNothingElse()
{
    // Most CS2 stations keep their prefab's name, so a real city exports a
    // dozen stops all called 现代地铁站 and the map stops working as a map:
    // measured across four real cities, 35-72% of drawn labels are repeated
    // asset defaults, and 安岭市 draws 32 stations under 7 distinct names. The
    // sidecar could already move a label, drag a segment and add an icon, but
    // not fix the one thing that makes those maps unreadable.
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-small.json");
    MetroExportDocument document = MetroJsonLoader.LoadFromFile(samplePath).Document!;

    // Give one stop the game's default name, the way an unrenamed station
    // arrives, and leave a second untouched as a control.
    MetroStation defaulted = document.Network!.Stations!.Single(station => station.Id == "station_market");
    defaulted.Name = "现代地铁站";

    string plain = new MetroSvgRenderer().Render(document, new SvgRenderOptions()).Svg;
    Assert(plain.Contains("现代地铁站"), "Premise failed: the default name was not drawn at all.");

    LayoutOverrideDocument overrides = new LayoutOverrideDocument();
    Assert(StationNames.Set(overrides, document.Network!.Stations!, "station_market", "市场街站"), "Naming a station reported no change.");
    string renamed = new MetroSvgRenderer().Render(
        document, new SvgRenderOptions { LayoutOverrides = overrides }).Svg;

    Assert(renamed.Contains("市场街站"), "The station's new name was not drawn.");
    Assert(!renamed.Contains("现代地铁站"), "The default name was still drawn after the rename.");
    Assert(renamed.Contains("Central"), "Renaming one station dropped another station's label.");

    // A renamed stop is a named stop. If it still counted as generic it would
    // be the first label dropped when the map crowds, which would undo the
    // rename exactly where the player needed it.
    SvgRenderOptions hideGeneric = new SvgRenderOptions { HideGenericStationLabels = true };
    Assert(!new MetroSvgRenderer().Render(document, hideGeneric).Svg.Contains("现代地铁站"),
        "Premise failed: HideGenericStationLabels did not drop the default name.");
    Assert(new MetroSvgRenderer().Render(
            document,
            new SvgRenderOptions { HideGenericStationLabels = true, LayoutOverrides = overrides })
        .Svg.Contains("市场街站"),
        "HideGenericStationLabels dropped a station the player had named.");

    // The rename is display-only: it must not move anything or change what the
    // map asserts about the network. Station geometry is the observable part of
    // that, and it has to be byte-identical.
    Assert(StationMarkupOf(plain) == StationMarkupOf(renamed),
        "Renaming a station changed the drawn network, not just the label.");
}

static void StationNamesSurviveTheGameHandingOutNewIds()
{
    // The game renumbers its entities on every load: 19 of 24 consecutive real
    // exports share no station id at all, with every station where it was.
    MetroExportDocument Export(string idSuffix, params (string Id, double X, double Z)[] stops) => new()
    {
        Network = new MetroNetwork
        {
            Stations = stops.Select(stop => new MetroStation
            {
                Id = stop.Id + idSuffix,
                Name = "现代地铁站",
                Position = new MetroPosition { X = stop.X, Z = stop.Z },
                Lines = ["line"]
            }).ToList(),
            Lines = [new MetroLine { Id = "line", Name = "1号线", Color = "#C02323", Stops = stops.Select(stop => stop.Id + idSuffix).ToList() }]
        }
    };

    MetroExportDocument before = Export("_1", ("a", 0, 0), ("b", 30, 0), ("c", 2000, 0));
    LayoutOverrideDocument overrides = new();
    StationNames.Set(overrides, before.Network!.Stations!, "a_1", "东站");
    StationNames.Set(overrides, before.Network!.Stations!, "b_1", "西站");

    // Reloaded, and "b" rebuilt 14 m towards "a" -- which puts it within reach of
    // both names. Each has to end up on its own station all the same.
    MetroExportDocument after = Export("_2", ("a", 0, 0), ("b", 16, 0), ("c", 2000, 0));
    string svg = new MetroSvgRenderer().Render(after, new SvgRenderOptions { LayoutOverrides = overrides }).Svg;
    string LabelOf(string stationId) => XDocument.Parse(svg).Descendants()
        .Single(element => (string?)element.Attribute("class") == "station-label"
            && (string?)element.Attribute("data-station-id") == stationId).Value;
    Assert(LabelOf("a_2") == "东站", $"Station a came back as {LabelOf("a_2")}.");
    Assert(LabelOf("b_2") == "西站", $"Station b came back as {LabelOf("b_2")}.");
    Assert(LabelOf("c_2") == "现代地铁站", "A name landed on a station nobody named.");

    // Round-trips through the file, and is edited in place rather than doubled up.
    string path = Path.Combine(Path.GetTempPath(), $"station-names-{Guid.NewGuid():N}.json");
    try
    {
        LayoutOverrideLoader.SaveToFile(path, overrides);
        LayoutOverrideDocument loaded = LayoutOverrideLoader.LoadFromFile(path);
        Assert(StationNames.Set(loaded, after.Network!.Stations!, "a_2", "新东站"), "Renaming after a reload changed nothing.");
        Assert(loaded.Names.Count == 2 && StationNames.Resolve(after.Network!.Stations!, loaded)["a_2"] == "新东站",
            "Renaming after a reload left the old name behind.");

        // metro-export.json is overwritten by whichever city exported last.
        // Another city must neither show these names nor throw them away.
        MetroExportDocument otherCity = Export("_9", ("x", 90000, 0), ("y", 91000, 0));
        Assert(StationNames.Resolve(otherCity.Network!.Stations!, loaded).Count == 0, "Another city picked up this city's names.");
        StationNames.Set(loaded, otherCity.Network!.Stations!, "x_9", "别的城市");
        Assert(StationNames.Resolve(after.Network!.Stations!, loaded).Count == 2, "Naming a stop in another city lost this city's names.");

        Assert(StationNames.Set(loaded, after.Network!.Stations!, "a_2", " "), "Clearing a name reported no change.");
        Assert(!StationNames.Resolve(after.Network!.Stations!, loaded).ContainsKey("a_2"), "A cleared name is still applied.");
        Assert(!StationNames.Set(loaded, after.Network!.Stations!, "a_2", ""), "Clearing a name twice reported a change.");
    }
    finally
    {
        File.Delete(path);
    }
}

static void StationNameListFollowsTheLinesAndFindsUnnamedStops()
{
    MetroStation Stop(string id, string name, double x) => new() { Id = id, Name = name, Position = new MetroPosition { X = x, Z = 0 } };
    MetroExportDocument document = new()
    {
        Network = new MetroNetwork
        {
            Stations =
            [
                Stop("road3", "两车道道路", 300), Stop("named", "市政府站", 100), Stop("pair2", "区政府站", 600), Stop("road1", "两车道道路", 200),
                Stop("asset", "现代地铁站", 400), Stop("road2", "两车道道路", 250), Stop("pair1", "区政府站", 500), Stop("rail", "城际出口", 900)
            ],
            Lines =
            [
                new MetroLine { Id = "r", Name = "城际 1 号线", Mode = "train", Stops = ["rail", "named"] },
                new MetroLine { Id = "1", Name = "1号线", Stops = ["named", "road1", "road2", "road3"] },
                new MetroLine { Id = "2", Name = "2号线", Stops = ["asset", "road2", "pair1", "pair2"] }
            ]
        }
    };

    IReadOnlyList<StationNameEntry> list = StationNames.List(document, null);
    string order = string.Join(",", list.Select(entry => entry.StationId));
    Assert(order == "named,road1,road2,road3,asset,pair1,pair2", $"The list does not follow the lines: {order}.");
    Assert(string.Join(",", list.Single(entry => entry.StationId == "road2").Lines) == "1号线,2号线", "An interchange does not list both its lines.");

    // Three of a name is a default even when it is in nobody's list of defaults.
    // Two is how players mark a transfer between separate buildings.
    string unnamed = string.Join(",", list.Where(entry => entry.NeedsName).Select(entry => entry.StationId));
    Assert(unnamed == "road1,road2,road3,asset", $"Wrong stations reported as unnamed: {unnamed}.");

    HashSet<string> drawn = XDocument.Parse(new MetroSvgRenderer().Render(document, new SvgRenderOptions()).Svg)
        .Descendants()
        .Select(element => (string?)element.Attribute("data-station-id"))
        .Where(id => id is not null)
        .ToHashSet()!;
    Assert(drawn.SetEquals(list.Select(entry => entry.StationId)), "The list and the map do not show the same stations.");
}

/// <summary>
/// Every station marker, which carries position, radius and interchange state.
/// Deliberately not the labels: "station" as a whole class token, so
/// <c>station interchange</c> is in and <c>station-label</c> is out.
/// </summary>
static string StationMarkupOf(string svg)
{
    return string.Join(
        "\n",
        XDocument.Parse(svg)
            .Descendants()
            .Where(element => (((string?)element.Attribute("class")) ?? string.Empty)
                .Split(' ')
                .Contains("station"))
            .Select(element => element.ToString()));
}

/// <summary>Share of drawn segments whose bearing is within a degree of a 45-degree multiple.</summary>
static double MeasureExactlyOnHeading(SvgRenderResult result)
{
    XDocument xml = XDocument.Parse(result.Svg);
    int total = 0;
    int aligned = 0;
    foreach (XElement route in GetRouteElements(xml))
    {
        List<(double X, double Y)> points = SplitPoints((string?)route.RouteGeometryPoints()).ToList();
        for (int i = 1; i < points.Count; i++)
        {
            if (Distance(points[i - 1], points[i]) < 4)
            {
                continue;
            }

            double degrees = (Math.Atan2(points[i].Y - points[i - 1].Y, points[i].X - points[i - 1].X) * 180 / Math.PI) % 180;
            if (degrees < 0)
            {
                degrees += 180;
            }

            total++;
            double error = Enumerable.Range(0, 5).Min(k => Math.Abs(degrees - (k * 45)));
            if (error <= 1.0)
            {
                aligned++;
            }
        }
    }

    return total == 0 ? 0 : 100.0 * aligned / total;
}

/// <summary>
/// Length of cd that runs within <paramref name="tolerance"/> of the line through
/// ab and inside ab's extent. Zero unless the two are near parallel -- two strokes
/// of width w overlap on screen exactly when their centrelines are closer than w.
/// </summary>
static double CollinearOverlap(
    (double X, double Y) a,
    (double X, double Y) b,
    (double X, double Y) c,
    (double X, double Y) d,
    double tolerance)
{
    double abx = b.X - a.X;
    double aby = b.Y - a.Y;
    double abLength = Math.Sqrt((abx * abx) + (aby * aby));
    double cdx = d.X - c.X;
    double cdy = d.Y - c.Y;
    double cdLength = Math.Sqrt((cdx * cdx) + (cdy * cdy));
    if (abLength < 1e-9 || cdLength < 1e-9)
    {
        return 0;
    }

    double ux = abx / abLength;
    double uy = aby / abLength;
    if (Math.Abs(((cdx / cdLength) * uy) - ((cdy / cdLength) * ux)) > 0.09)
    {
        return 0;
    }

    double nx = -uy;
    double ny = ux;
    double first = ((c.X - a.X) * nx) + ((c.Y - a.Y) * ny);
    double second = ((d.X - a.X) * nx) + ((d.Y - a.Y) * ny);
    if (Math.Abs(first) > tolerance || Math.Abs(second) > tolerance)
    {
        return 0;
    }

    double startAlong = ((c.X - a.X) * ux) + ((c.Y - a.Y) * uy);
    double endAlong = ((d.X - a.X) * ux) + ((d.Y - a.Y) * uy);
    double low = Math.Max(0, Math.Min(startAlong, endAlong));
    double high = Math.Min(abLength, Math.Max(startAlong, endAlong));
    return Math.Max(0, high - low);
}

static void SnappedLayoutStaysClearOfTheHeaderBanner()
{
    // The snap changes the content bounding box, so it has to run before the fit
    // -- and the fit has to be allowed to shrink. It was not: growth was clamped
    // at 1.0 on the theory that shrinking wastes space, which is true only while
    // the content is smaller than the canvas. A ratio below one means it is
    // larger, and refusing to act on that put a station label over the header
    // banner on two corpus networks (谢菲尔德-0725 overlapped it by 18px).
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-large-network.json");
    MetroExportDocument document = MetroJsonLoader.LoadFromFile(samplePath).Document!;

    SvgRenderResult result = new MetroSvgRenderer().Render(
        document, new SvgRenderOptions { LayoutMode = SvgLayoutMode.SchematicBeta, MapStyle = SvgMapStyle.TransitMap });
    XDocument xml = XDocument.Parse(result.Svg);

    double width = ReadDouble(xml.Root!.Attribute("width"));
    double height = ReadDouble(xml.Root!.Attribute("height"));

    // The banner is the full-width bar at the top; the page background is not it.
    double banner = 0;
    foreach (XElement rect in xml.Descendants().Where(element => element.Name.LocalName == "rect"))
    {
        double rectWidth = ReadDouble(rect.Attribute("width"));
        double rectTop = ReadDouble(rect.Attribute("y"));
        double rectHeight = ReadDouble(rect.Attribute("height"));
        if (rectWidth > width * 0.85 && rectTop < height * 0.1 && rectHeight < height * 0.15)
        {
            banner = Math.Max(banner, rectTop + rectHeight);
        }
    }

    Assert(banner > 0, "Could not find the header banner; this test is not checking anything.");

    foreach (XElement circle in xml.Descendants()
        .Where(element => element.Name.LocalName == "circle" && element.Attribute("data-station-id") is not null))
    {
        double top = ReadDouble(circle.Attribute("cy")) - ReadDouble(circle.Attribute("r"));
        Assert(top >= banner, $"A station marker sits {banner - top:F0}px into the header banner.");
    }

    foreach (XElement label in xml.Descendants()
        .Where(element => element.Name.LocalName == "text" && ((string?)element.Attribute("class"))?.Contains("station-label") == true))
    {
        double top = ReadDouble(label.Attribute("y")) - 14;
        Assert(top >= banner, $"A station label sits {banner - top:F0}px into the header banner.");
    }
}

static void DensityReliefOnlyTreatsNetworksThatAreUneven()
{
    // Relief expands the dense core at the sparse rim's expense, the way a real
    // transit map draws its centre at a larger effective scale. It is a treatment
    // for uneven density, and applying it to a network that is already even buys
    // nothing while costing the distortion anyway: the two corpus networks it hurt
    // worst were the two with the least spread to begin with, 安岭市 going from 6%
    // crowded to 47%. Hence the gate, and hence this test.
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-large-network.json");
    MetroExportDocument document = MetroJsonLoader.LoadFromFile(samplePath).Document!;

    SvgRenderResult relieved = new MetroSvgRenderer().Render(
        document, new SvgRenderOptions { LayoutMode = SvgLayoutMode.SchematicBeta });
    SvgRenderResult plain = new MetroSvgRenderer().Render(
        document, new SvgRenderOptions { LayoutMode = SvgLayoutMode.SchematicBeta, EnableDensityRelief = false });

    string audit = relieved.Warnings.FirstOrDefault(w => w.StartsWith("Density relief", StringComparison.Ordinal)) ?? string.Empty;
    Assert(audit.Length > 0, "The density relief pass reported nothing; it is not running.");

    if (audit.Contains("skipped", StringComparison.Ordinal))
    {
        // The gate fired. Then the layout must be untouched, byte for byte.
        Assert(relieved.Svg == plain.Svg,
            "Density relief reported that it skipped an even network, but the output changed anyway.");
        return;
    }

    Assert(MeasureSpacingSpread(relieved) <= MeasureSpacingSpread(plain) + 0.01,
        $"Relief left the spacing spread worse: {MeasureSpacingSpread(plain):F2}x -> {MeasureSpacingSpread(relieved):F2}x.");

    // The snap runs after the relief and is what restores the headings. If relief
    // costs on-heading share, the two are in the wrong order.
    Assert(MeasureExactlyOnHeading(relieved) >= MeasureExactlyOnHeading(plain) - 2,
        "Density relief cost on-heading share; it must run before the octilinear snap, not after.");
}

/// <summary>
/// Ratio of sparse to dense local station spacing -- the 90th against the 10th
/// percentile of each station's distance to its third-nearest neighbour.
/// </summary>
static double MeasureSpacingSpread(SvgRenderResult result)
{
    XDocument xml = XDocument.Parse(result.Svg);
    List<(double X, double Y)> stations = xml
        .Descendants()
        .Where(element => element.Name.LocalName == "circle" && element.Attribute("data-station-id") is not null)
        .Select(element => (Id: (string?)element.Attribute("data-station-id"), Point: (ReadDouble(element.Attribute("cx")), ReadDouble(element.Attribute("cy")))))
        .GroupBy(entry => entry.Id)
        .Select(group => group.First().Point)
        .ToList();

    if (stations.Count < 8)
    {
        return 1;
    }

    List<double> spacing = [];
    foreach ((double X, double Y) station in stations)
    {
        List<double> distances = stations
            .Where(other => other != station)
            .Select(other => Distance(station, other))
            .OrderBy(distance => distance)
            .ToList();
        spacing.Add(distances[Math.Min(2, distances.Count - 1)]);
    }

    spacing.Sort();
    double dense = spacing[(int)(spacing.Count * 0.10)];
    double sparse = spacing[(int)(spacing.Count * 0.90)];
    return dense <= 0 ? 1 : sparse / dense;
}

static void PlainStopsAreLiftedOutOfBendsInterchangesAreNot()
{
    // A line that changes direction at a station puts a small dot in the crook of
    // the bend. rmp never does this -- it bends at invisible Virtual nodes -- and
    // it is one of the things that separates a drawn map from a plotted one.
    //
    // Interchanges are deliberately left alone: the interchange symbol is large
    // enough to own a bend and reads as intentional, where a plain stop wedged in
    // the angle reads as an accident.
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-large-network.json");
    MetroExportDocument document = MetroJsonLoader.LoadFromFile(samplePath).Document!;

    (int Plain, int Interchange) lifted = MeasureStationCorners(new MetroSvgRenderer().Render(
        document, new SvgRenderOptions { LayoutMode = SvgLayoutMode.SchematicBeta }));
    (int Plain, int Interchange) asLaidOut = MeasureStationCorners(new MetroSvgRenderer().Render(
        document, new SvgRenderOptions { LayoutMode = SvgLayoutMode.SchematicBeta, EnableStationStraightRuns = false }));

    Assert(asLaidOut.Plain > 0, "The sample has no plain stop in a bend; this test proves nothing.");
    Assert(lifted.Plain < asLaidOut.Plain,
        $"Plain stops in bends went {asLaidOut.Plain} -> {lifted.Plain}; the pass is not lifting them.");
    Assert(lifted.Interchange >= asLaidOut.Interchange,
        $"Interchange corners went {asLaidOut.Interchange} -> {lifted.Interchange}; those are meant to be left alone.");
}

/// <summary>
/// Direction changes in the drawn geometry that land on a station, split by
/// whether that station is an interchange.
/// </summary>
static (int Plain, int Interchange) MeasureStationCorners(SvgRenderResult result)
{
    const double turnThreshold = 8.0;
    const double stationTolerance = 6.0;

    XDocument xml = XDocument.Parse(result.Svg);
    List<((double X, double Y) Point, bool Interchange)> stations = xml
        .Descendants()
        .Where(element => element.Name.LocalName == "circle" && element.Attribute("data-station-id") is not null)
        .Select(element => (
            Point: (ReadDouble(element.Attribute("cx")), ReadDouble(element.Attribute("cy"))),
            Interchange: ((string?)element.Attribute("class"))?.Contains("interchange") == true))
        .ToList();

    int plain = 0;
    int interchange = 0;
    foreach (string pathData in GetRouteElements(xml)
        .Select(route => (string?)route.Attribute("d") ?? string.Empty)
        .Distinct(StringComparer.Ordinal))
    {
        List<(double X, double Y)> drawn = ReadDrawnPolyline(pathData);
        for (int i = 1; i < drawn.Count - 1; i++)
        {
            if (TurnBetween(drawn[i - 1], drawn[i], drawn[i + 1]) < turnThreshold)
            {
                continue;
            }

            foreach (((double X, double Y) point, bool isInterchange) in stations)
            {
                if (Distance(point, drawn[i]) > stationTolerance)
                {
                    continue;
                }

                if (isInterchange)
                {
                    interchange++;
                }
                else
                {
                    plain++;
                }

                break;
            }
        }
    }

    return (plain, interchange);
}

/// <summary>
/// The polyline a rounded path traces. A corner is emitted as "L entry Q vertex
/// exit", so the corner itself is the quadratic's control point and the two
/// retreat points are not vertices of the drawn line.
/// </summary>
static List<(double X, double Y)> ReadDrawnPolyline(string pathData)
{
    List<(double X, double Y)> drawn = [];
    string[] tokens = pathData.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    for (int i = 0; i < tokens.Length; i++)
    {
        if (tokens[i] is "M" or "L")
        {
            drawn.Add(ParsePathPoint(tokens[i + 1]));
            i++;
        }
        else if (tokens[i] == "Q")
        {
            if (drawn.Count > 0)
            {
                drawn.RemoveAt(drawn.Count - 1);
            }

            drawn.Add(ParsePathPoint(tokens[i + 1]));
            i += 2;
        }
    }

    return drawn;
}

static double TurnBetween((double X, double Y) from, (double X, double Y) vertex, (double X, double Y) to)
{
    double ax = from.X - vertex.X;
    double ay = from.Y - vertex.Y;
    double bx = to.X - vertex.X;
    double by = to.Y - vertex.Y;
    double la = Math.Sqrt((ax * ax) + (ay * ay));
    double lb = Math.Sqrt((bx * bx) + (by * by));
    if (la < 1e-9 || lb < 1e-9)
    {
        return 0;
    }

    double dot = Math.Clamp(((ax * bx) + (ay * by)) / (la * lb), -1, 1);
    return 180 - (Math.Acos(dot) * 180 / Math.PI);
}

static void SchematicAnnealIsUntouchedByTheBetaPasses()
{
    // The beta passes move station positions. Anyone with a layout they have
    // adjusted by hand, or a map they have already printed, should opt into that
    // rather than find it, so schematic-anneal has to keep producing exactly what
    // it produced before the passes existed.
    string samplePath = Path.Combine(FindRepositoryRoot(), "samples", "sample-metro-large-network.json");
    MetroExportDocument document = MetroJsonLoader.LoadFromFile(samplePath).Document!;

    SvgRenderResult anneal = new MetroSvgRenderer().Render(
        document, new SvgRenderOptions { LayoutMode = SvgLayoutMode.SchematicAnneal });

    foreach (string marker in new[] { "Octilinear snap", "Density relief" })
    {
        Assert(!anneal.Warnings.Any(w => w.StartsWith(marker, StringComparison.Ordinal)),
            $"schematic-anneal ran the beta pass '{marker}'; it is supposed to be beta-only.");
    }

    // Turning the beta options off inside beta must land back on the annealed
    // geometry, which is the same statement from the other side.
    SvgRenderResult betaWithNothingOn = new MetroSvgRenderer().Render(document, new SvgRenderOptions
    {
        LayoutMode = SvgLayoutMode.SchematicBeta,
        EnableOctilinearSnap = false,
        EnableDensityRelief = false,
        EnableStationStraightRuns = false,
    });

    Assert(
        MeasureExactlyOnHeading(betaWithNothingOn) < MeasureExactlyOnHeading(new MetroSvgRenderer().Render(
            document, new SvgRenderOptions { LayoutMode = SvgLayoutMode.SchematicBeta })),
        "Beta with every pass disabled still aligned as well as beta with them on; the switches do nothing.");
}

static IReadOnlyList<XElement> GetRouteElements(XDocument xml)
{
    return xml
        .Descendants()
        .Where(element => element.Name.LocalName == "path" && (string?)element.Attribute("class") == "route")
        .ToList();
}

static IReadOnlyList<XElement> GetSchematicV2ParallelCorridorElements(XDocument xml)
{
    return xml
        .Descendants()
        .Where(element => element.Name.LocalName == "polyline" && (string?)element.Attribute("class") == "schematic-v2-parallel-corridor")
        .ToList();
}

static IReadOnlyList<XElement> GetSchematicV2ParallelCorridorKnockouts(XDocument xml)
{
    return xml
        .Descendants()
        .Where(element => element.Name.LocalName == "polyline" && (string?)element.Attribute("data-schematic-v2-parallel-corridor-knockout") == "true")
        .ToList();
}

static IReadOnlyList<XElement> GetSchematicMapCrossingBridgeElements(XDocument xml)
{
    return xml
        .Descendants()
        .Where(element => element.Name.LocalName == "polyline" && (string?)element.Attribute("data-schematic-map-crossing-bridge") == "true")
        .ToList();
}

static XElement GetStationCircle(XDocument xml, string stationId)
{
    return xml
        .Descendants()
        .First(element => element.Name.LocalName == "circle"
            && (string?)element.Attribute("data-station-id") == stationId);
}

static XElement GetStationLabel(XDocument xml, string stationId)
{
    return xml
        .Descendants()
        .First(element => element.Name.LocalName == "text"
            && (string?)element.Attribute("class") == "station-label"
            && (string?)element.Attribute("data-station-id") == stationId);
}

static (double X, double Y) GetStationCenter(XDocument xml, string stationId)
{
    XElement station = GetStationCircle(xml, stationId);
    return (ReadDouble(station.Attribute("cx")), ReadDouble(station.Attribute("cy")));
}

static IReadOnlyList<XElement> GetSharedCorridorRouteElements(XDocument xml)
{
    return xml
        .Descendants()
        .Where(element => element.Name.LocalName == "path"
            && (string?)element.Attribute("data-shared-corridor") == "true")
        .ToList();
}

static IReadOnlyList<TestRect> GetRouteBadgeBoxes(XDocument xml)
{
    return xml
        .Descendants()
        .Where(element => element.Name.LocalName == "g" && (string?)element.Attribute("class") == "route-badge")
        .Select(group =>
        {
            XElement rect = group.Elements().First(element => element.Name.LocalName == "rect");
            string name = (string?)group.Attribute("data-display-family-key") ?? "unknown";
            return new TestRect(
                name,
                ReadDouble(rect.Attribute("x")),
                ReadDouble(rect.Attribute("y")),
                ReadDouble(rect.Attribute("width")),
                ReadDouble(rect.Attribute("height")));
        })
        .ToList();
}

static bool HasSharedCorridorStyle(XDocument xml)
{
    return GetSharedCorridorRouteElements(xml).Count > 0;
}

static IReadOnlyList<XElement> GetExpressMarkerElements(XDocument xml)
{
    return xml
        .Descendants()
        .Where(element => (element.Name.LocalName == "path" || element.Name.LocalName == "polyline")
            && (string?)element.Attribute("data-express-marker") == "white-center-stripe")
        .ToList();
}

static bool HasVisibleLabel(XDocument xml, string stationId)
{
    return xml
        .Descendants()
        .Any(element => element.Name.LocalName == "text"
            && ((string?)element.Attribute("class")) == "station-label"
            && (string?)element.Attribute("data-station-id") == stationId);
}

static bool HasStationCircle(XDocument xml, string stationId)
{
    return xml
        .Descendants()
        .Any(element => element.Name.LocalName == "circle"
            && (string?)element.Attribute("data-station-id") == stationId);
}

static int CountVisibleStationLabels(XDocument xml)
{
    return xml
        .Descendants()
        .Count(element => element.Name.LocalName == "text"
            && ((string?)element.Attribute("class")) == "station-label"
            && !string.IsNullOrWhiteSpace((string?)element.Attribute("data-station-id")));
}

static IEnumerable<(double X, double Y)> SplitPoints(string? points)
{
    foreach (string pair in (points ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries))
    {
        string[] parts = pair.Split(',', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2)
        {
            yield return (double.Parse(parts[0], CultureInfo.InvariantCulture), double.Parse(parts[1], CultureInfo.InvariantCulture));
        }
    }
}

static bool ContainsAdjacentSegment(
    IReadOnlyList<(double X, double Y)> points,
    (double X, double Y) a,
    (double X, double Y) b)
{
    for (int i = 1; i < points.Count; i++)
    {
        bool forward = Distance(points[i - 1], a) < 0.001 && Distance(points[i], b) < 0.001;
        bool reverse = Distance(points[i - 1], b) < 0.001 && Distance(points[i], a) < 0.001;
        if (forward || reverse)
        {
            return true;
        }
    }

    return false;
}

static int FindPointIndex(IReadOnlyList<(double X, double Y)> points, (double X, double Y) target)
{
    for (int i = 0; i < points.Count; i++)
    {
        if (Distance(points[i], target) < 0.001)
        {
            return i;
        }
    }

    return -1;
}

static void AssertValidSvg(XDocument xml, string context)
{
    XElement root = xml.Root ?? throw new InvalidOperationException($"{context}: SVG XML had no root element.");
    Assert(root.Name.LocalName == "svg", $"{context}: XML root was not <svg>.");
    Assert(root.Name.NamespaceName == "http://www.w3.org/2000/svg", $"{context}: SVG namespace was missing.");
    Assert(root.Descendants().Any(element => element.Name.LocalName == "title"), $"{context}: SVG did not contain a <title> element.");
}

static void SetInternalOption<T>(SvgRenderOptions options, string propertyName, T value)
{
    PropertyInfo? property = typeof(SvgRenderOptions).GetProperty(
        propertyName,
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    Assert(property is not null, $"SvgRenderOptions did not contain internal option '{propertyName}'.");
    property!.SetValue(options, value);
}

static void AssertSvgContains(string svg, string expected, string context)
{
    Assert(svg.Contains(expected, StringComparison.Ordinal), $"{context}: SVG did not contain '{expected}'.");
}

static string FindRepositoryRoot()
{
    DirectoryInfo? directory = new(AppContext.BaseDirectory);
    while (directory is not null)
    {
        if (Directory.Exists(Path.Combine(directory.FullName, "samples")))
        {
            return directory.FullName;
        }

        directory = directory.Parent;
    }

    throw new InvalidOperationException("Could not locate repository root containing the samples folder.");
}

static IntercityGeometryFixture LoadIntercityGeometryFixture(string fileName)
{
    string path = Path.Combine(FindRepositoryRoot(), "samples", "intercity-geographic", fileName);
    IntercityGeometryFixture? fixture = JsonSerializer.Deserialize<IntercityGeometryFixture>(
        File.ReadAllText(path),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    return fixture ?? throw new InvalidOperationException($"Could not load intercity geometry fixture '{fileName}'.");
}

static double CanvasDistance(IntercityCanvasPoint first, IntercityCanvasPoint second)
{
    double dx = first.X - second.X;
    double dy = first.Y - second.Y;
    return Math.Sqrt(dx * dx + dy * dy);
}

static double ReadDouble(XAttribute? attribute)
{
    return double.Parse(attribute?.Value ?? "0", CultureInfo.InvariantCulture);
}

static double ReadStrokeWidth(XElement route)
{
    string? style = (string?)route.Attribute("style");
    Assert(!string.IsNullOrWhiteSpace(style), "Expected route to include a stroke-width style.");
    const string marker = "stroke-width:";
    int markerIndex = style!.IndexOf(marker, StringComparison.Ordinal);
    Assert(markerIndex >= 0, "Expected route style to include stroke-width.");
    int valueStart = markerIndex + marker.Length;
    int valueEnd = style.IndexOf(';', valueStart);
    string value = valueEnd >= 0
        ? style[valueStart..valueEnd]
        : style[valueStart..];
    return double.Parse(value.Trim(), CultureInfo.InvariantCulture);
}

static double MaxSegmentLength(IReadOnlyList<(double X, double Y)> points)
{
    double maxLength = 0;
    for (int i = 1; i < points.Count; i++)
    {
        double dx = points[i].X - points[i - 1].X;
        double dy = points[i].Y - points[i - 1].Y;
        maxLength = Math.Max(maxLength, Math.Sqrt(dx * dx + dy * dy));
    }

    return maxLength;
}

static double Distance((double X, double Y) a, (double X, double Y) b)
{
    double dx = a.X - b.X;
    double dy = a.Y - b.Y;
    return Math.Sqrt(dx * dx + dy * dy);
}

static bool IsOctilinearSegment((double X, double Y) a, (double X, double Y) b)
{
    double dx = Math.Abs(a.X - b.X);
    double dy = Math.Abs(a.Y - b.Y);
    return dx < 0.001 || dy < 0.001 || Math.Abs(dx - dy) < 0.001;
}

static double DistancePointToLine((double X, double Y) point, (double X, double Y) start, (double X, double Y) end)
{
    double dx = end.X - start.X;
    double dy = end.Y - start.Y;
    double denominator = Math.Sqrt(dx * dx + dy * dy);
    if (denominator <= 0.001)
    {
        return Distance(point, start);
    }

    return Math.Abs(((end.X - start.X) * (start.Y - point.Y)) - ((start.X - point.X) * (end.Y - start.Y))) / denominator;
}

static double CalculateTurnAngleDegrees((double X, double Y) previous, (double X, double Y) current, (double X, double Y) next)
{
    double ax = previous.X - current.X;
    double ay = previous.Y - current.Y;
    double bx = next.X - current.X;
    double by = next.Y - current.Y;
    double aLength = Math.Sqrt(ax * ax + ay * ay);
    double bLength = Math.Sqrt(bx * bx + by * by);
    if (aLength <= 0.001 || bLength <= 0.001)
    {
        return 180;
    }

    double cosine = (ax * bx + ay * by) / (aLength * bLength);
    cosine = Math.Clamp(cosine, -1, 1);
    return Math.Acos(cosine) * 180 / Math.PI;
}

static void AssertAlmostEqual(double actual, double expected, string message)
{
    if (Math.Abs(actual - expected) > 0.0001)
    {
        throw new InvalidOperationException($"{message} Expected {expected:0.####}, got {actual:0.####}.");
    }
}

static int ReadInt(XAttribute? attribute)
{
    return int.Parse(attribute?.Value ?? "0", CultureInfo.InvariantCulture);
}

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}
}

readonly record struct TestRect(string Name, double X, double Y, double Width, double Height)
{
    public bool Overlaps(TestRect other, double padding = 0)
    {
        return X - padding < other.X + other.Width + padding
            && X + Width + padding > other.X - padding
            && Y - padding < other.Y + other.Height + padding
            && Y + Height + padding > other.Y - padding;
    }
}

internal sealed record SampleExpectation(
    string FileName,
    string CityName,
    IReadOnlyList<string> ExpectedText,
    int ExpectedRouteCount,
    bool ExpectInterchange);

internal sealed record ServiceLineSpec(
    string Id,
    string Name,
    IReadOnlyList<string> Stops,
    List<MetroPathPoint> PathPoints);

internal sealed record SchematicLineSpec(
    string Id,
    string Name,
    IReadOnlyList<string> Stops);

internal sealed record StationAnchorSpec(
    string Id,
    double X,
    double Z,
    IReadOnlyList<string> Lines,
    bool IsInterchange = false);

internal sealed record RenderedSample(
    MetroExportDocument Document,
    MetroLoadResult LoadResult,
    string Svg,
    XDocument Xml);

internal sealed class IntercityGeometryFixture
{
    public List<GeographicPoint> CityAnchors { get; set; } = [];

    public List<GeographicPoint> RoutePoints { get; set; } = [];

    public IntercityGeometryFixtureExpectation Expected { get; set; } = new();
}

internal sealed class IntercityGeometryFixtureExpectation
{
    public int PolylineCount { get; set; }

    public int ContinuationCount { get; set; }
}

static class RouteGeometryXmlExtensions
{
    /// <summary>
    /// Route strokes are drawn as rounded &lt;path&gt; elements and carry their
    /// underlying polyline in <c>data-points</c>; everything else still uses the
    /// SVG <c>points</c> attribute.
    /// </summary>
    public static XAttribute? RouteGeometryPoints(this XElement element)
    {
        return element.Attribute("data-points") ?? element.Attribute("points");
    }

    /// <summary>
    /// The layout polyline behind a drawn route, whichever way the renderer
    /// recorded it. The desktop keeps it verbatim in <c>data-points</c>; the
    /// in-game renderer has no editor to serve, so it only emits the rounded
    /// <c>d</c> and the vertices are read back out of it.
    /// </summary>
    public static string RouteLayoutPoints(this XElement element)
    {
        XAttribute? recorded = element.RouteGeometryPoints();
        if (recorded is not null)
        {
            return (string?)recorded ?? string.Empty;
        }

        return VerticesFromPathData((string?)element.Attribute("d"));
    }

    /// <summary>
    /// Recovers the corner vertices from rounded path data. A rounded corner is
    /// written as "L entry Q vertex exit", so the vertex is the quadratic's
    /// control point and the two retreat points are scaffolding.
    /// </summary>
    public static string VerticesFromPathData(string? pathData)
    {
        string[] tokens = (pathData ?? string.Empty).Split([' '], StringSplitOptions.RemoveEmptyEntries);
        List<string> vertices = [];
        for (int i = 0; i < tokens.Length;)
        {
            switch (tokens[i])
            {
                case "M":
                case "L":
                    if (i + 1 < tokens.Length)
                    {
                        vertices.Add(tokens[i + 1]);
                    }

                    i += 2;
                    break;
                case "Q":
                    if (vertices.Count > 0)
                    {
                        vertices.RemoveAt(vertices.Count - 1);   // the entry retreat point
                    }

                    if (i + 1 < tokens.Length)
                    {
                        vertices.Add(tokens[i + 1]);             // the corner itself
                    }

                    i += 3;                                      // skip the exit retreat point
                    break;
                default:
                    i++;
                    break;
            }
        }

        return string.Join(" ", vertices);
    }
}
