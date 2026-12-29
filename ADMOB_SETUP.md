# Rewarded coffee ads

The coffee continue uses AdMob rewarded ads. The main scene starts with Google's
test ad units enabled; these show test ads and do not generate production revenue.
Only an earned-reward callback grants the existing three-life reward.

## AdMob configuration

1. Verify the Android and iOS app IDs under **Assets > Google Mobile Ads >
   Settings** belong to your AdMob apps. App IDs contain `~` and are different
   from ad unit IDs.
2. In AdMob, create a **rewarded** ad unit for each platform you intend to ship.
   In the Main scene, select the GameObject with the `Ads` component and enter
   those IDs in its Android and iOS Rewarded Ad Unit Id fields.
3. Configure and publish the applicable messages in **AdMob > Privacy &
   messaging**, and ensure your privacy policy and store disclosures reflect
   your actual data practices. Review any requirements for your audience,
   including children. The game uses UMP to update consent on launch and
   exposes **Ad privacy** in Settings when UMP requires a privacy-options entry.
4. Keep **Use Test Ads** enabled while developing. Build and test on a device:
   confirm a completed ad grants and saves three lives, closing without earning
   the reward grants none, and an unavailable ad shows a message and leaves
   the button usable. Also test privacy choices and offline behavior.
5. Before release, enter the production unit ID for every shipping platform and
   disable **Use Test Ads** on the `Ads` component. Configure test devices if
   testing with your own ad units; do not click live ads during development.
   Complete any AdMob app approval and store setup required for ad serving.

Ads can be unavailable even with a correct setup. The game retries loading in
the background and reports when no ad is ready. Inspect device logs for consent,
initialization, loading, or display errors.

References: [AdMob rewarded ads for Unity](https://developers.google.com/admob/unity/rewarded)
and [privacy and messaging for Unity](https://developers.google.com/admob/unity/privacy).
