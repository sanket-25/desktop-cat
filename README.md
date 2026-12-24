<div align="center">

<img src="icon.png" width="128" alt="Tiny Cat">

# Tiny Cat

**A tiny cat that lives on your Windows desktop.**

It wanders over your windows, chases a yarn ball, stalks your mouse and falls asleep when it's tired.

### [⬇ Download for Windows](https://github.com/sanket-25/desktop-cat/releases/latest/download/TinyCat.exe)

Free and open source · Windows 10 and 11 · Nothing to install

</div>

![The cat walking, running, sitting, washing, sleeping, pouncing, leaping and being petted, in four colours](preview.png)

## Get started

1. [Download **TinyCat.exe**](https://github.com/sanket-25/desktop-cat/releases/latest/download/TinyCat.exe).
2. Double-click it. The cat says hello near the bottom of your screen.

That's it. To send the cat away, right-click it and choose **Goodbye (quit)**.

### If Windows shows a warning

Tiny Cat is new and isn't code-signed yet, so Windows doesn't recognise it.

- **"Windows protected your PC"**: if you're happy to run it, choose **More info**, then **Run anyway**.
- **"Smart App Control blocked an app"**: this version can't run on that PC. Please don't turn Smart App Control off just for a cat.

All the code is in this repository, and GitHub builds the download directly from it.

## Playing with your cat

| Do this | And the cat… |
| --- | --- |
| Click it or stroke it with the mouse | purrs, with hearts |
| Drag it | dangles until you put it down |
| Right-click it | opens its menu |

From the menu you can:

- throw the yarn ball
- have it chase your mouse, or stop it doing that by itself
- call it over or send it for a nap
- pick a colour: ginger, grey, black or cream
- pick a size: tiny, small or big

Left alone, it walks, runs, plays, washes its face, chases its tail and naps.

## Questions

**Where did my cat go?**
It hides while a video, game or slideshow is fullscreen, and comes back afterwards. You can also right-click the cat icon near the clock (it may be under the **^** arrow) and choose **Come here**.

**Will it get in my way?**
It never takes over your keyboard, and it lands beside your pointer rather than on it. If it sits on something you need, drag it away.

**Does it start with Windows?**
No. Double-click it whenever you want company.

**Does it collect anything?**
No. It never connects to the internet. It reads where your pointer is so it can chase it, and checks whether the front window is fullscreen so it can hide.

**How do I remove it?**
Quit the cat and delete `TinyCat.exe`. Its colour and size choices are in `%LOCALAPPDATA%\TinyCat`, which you can delete too.

**Is there a Mac or phone version?**
Not at the moment.

## For developers

The whole cat is one C# file, drawn in code with WPF. Windows already includes everything needed to build it.

```powershell
.\build.ps1          # writes dist\TinyCat.exe
.\tests\test.ps1     # tests the menu, petting, dragging and saving
```

If PowerShell won't run scripts, start them with `powershell -ExecutionPolicy Bypass -File .\build.ps1`.

| File | What it is |
| --- | --- |
| `TinyCat.cs` | the cat: drawing, behaviour and menu |
| `Start Cat.cmd`, `TinyCat.ps1` | run it from the source without building |
| `build.ps1`, `app.manifest`, `TinyCat.ico` | build the app |
| `.github/workflows/build.yml` | builds and tests every push, and publishes a release for every `v*` tag |

Ideas, bug reports and pull requests are welcome in [Issues](https://github.com/sanket-25/desktop-cat/issues).

## License

[MIT](LICENSE). Use it, change it and share it.
