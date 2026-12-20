<!-- cratis-ai-managed: skills/cratis-product-screenshots/references/publication-review.md -->
# Review a shot before publishing it

Review the decoded output in the scratch directory, never a thumbnail or the first frame, and before the file is copied anywhere it could be uploaded from. The same review applies to a recording somebody else made; when its source system is unknown or was a hosted environment, do not publish it: re-record from a seeded local system instead.

## Inspect every frame

```bash
ffprobe -v error -show_entries format=duration,size -of json clip.gif
mkdir frames && ffmpeg -v error -i clip.gif -fps_mode passthrough frames/%04d.png
```

`ffprobe` prints the duration in seconds and the size in bytes. `-fps_mode passthrough` writes one image per decoded frame; sampling instead, for example with `-vf fps=1`, drops frames, and a path or token that is on screen for a moment escapes review. Look at every extracted frame, and at every still at full size.

Reject the capture when any frame shows:

- a host path, user name, machine name or shell history;
- an email address, including a realistic-looking seeded one, or a real person or organization;
- a token, password, connection string with credentials, session identifier or cookie;
- cost, billing or license data;
- a server address other than the loopback demo;
- state the shot does not claim and a viewer could misread, such as a disconnected observer left by an exited client, an error toast, an update notice or a half-loaded view.

## Check the claim

- Compare the frame with the values read back before capture: store and namespace, observer names and states, failed-partition rows, sequence numbers. A frame that differs from the observed state is re-captured, not explained in the caption.
- Caption and surrounding text may claim only what the frame and those reads show. One frame does not prove throughput, scale or behavior under load.
- When the product did something unexpected, or differs from its documentation, report that separately. Do not retouch the image to match the documentation.

## Check legibility at the target width

Scale a copy to the width the channel displays, open it at 100 percent and read the smallest label that matters. Ask the publishing project for its column width; a documentation or blog column is usually narrower than the capture, and a feed column narrower still.

- When labels fail, crop to the region that proves the claim, enlarge the terminal font, or split into several shots. Do not shrink a full window to fit.
- Keep a clip short enough to watch without scrubbing and small enough for the channel; check the channel's own limit instead of assuming one.

## Fix by re-capturing

Crop, or change the seed and render again. Blurring is a last resort for a region that cannot be seeded away, and a blurred shot is reviewed again in full. Never edit pixels to change what the product showed.

## Hand off

- Write alt text: for a still, the state shown; for a clip, the starting state, the action and the outcome.
- Keep the seed, the shot script or tape, the render settings, the resolved image ID, the tool and template versions, and the rerun command with the publishing project. Keep extracted frames and rejected takes out of the repository.
- Pass the accepted file to `cratis-social-feed-post` (in `cratis/content`) for a post or `cratis-engineering-docs-authoring` (in `cratis/documentation`) for a documentation page.
