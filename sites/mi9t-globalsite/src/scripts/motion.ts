import gsap from "gsap";
import { ScrollTrigger } from "gsap/ScrollTrigger";
import { SplitText } from "gsap/SplitText";
import Lenis from "lenis";
import "lenis/dist/lenis.css";

let bound = false;
let lenis: Lenis | null = null;
let ticker: ((time: number) => void) | null = null;
const splits: SplitText[] = [];

function reduced(): boolean {
  return window.matchMedia("(prefers-reduced-motion: reduce)").matches;
}

function isHome(): boolean {
  return document.body.dataset.smooth === "home";
}

function stopSmooth(): void {
  if (ticker) {
    gsap.ticker.remove(ticker);
    ticker = null;
  }
  lenis?.destroy();
  lenis = null;
  gsap.ticker.lagSmoothing(500, 33);
}

function revertSplits(): void {
  while (splits.length) splits.pop()?.revert();
}

function startSmooth(): void {
  if (!isHome() || reduced()) return;
  lenis = new Lenis({
    autoRaf: false,
    lerp: 0.085,
    wheelMultiplier: 0.9,
    touchMultiplier: 1,
    anchors: true
  });
  lenis.on("scroll", ScrollTrigger.update);
  ticker = (time) => lenis?.raf(time * 1000);
  gsap.ticker.add(ticker);
  gsap.ticker.lagSmoothing(0);
}

function splitHero(): void {
  document.querySelectorAll<HTMLElement>("[data-split]").forEach((element) => {
    const split = SplitText.create(element, { type: "chars", mask: "chars", charsClass: "split-char" });
    if (element.classList.contains("title-mark")) {
      split.chars.forEach((char) => char.setAttribute("data-char", "mark"));
    }
    splits.push(split);
    gsap.from(split.chars, {
      yPercent: 108,
      opacity: 0,
      duration: 0.72,
      stagger: 0.026,
      ease: "power3.out",
      clearProps: "opacity"
    });
  });
}

export function initMotion(): void {
  stopSmooth();
  revertSplits();
  ScrollTrigger.getAll().forEach((trigger) => trigger.kill());
  gsap.killTweensOf("[data-phone], [data-reveal], [data-hero] > *");

  const reduce = reduced();
  document.documentElement.classList.toggle("reduce-motion", reduce);
  if (reduce) return;

  gsap.registerPlugin(ScrollTrigger, SplitText);
  splitHero();

  const heroBits = [...document.querySelectorAll("[data-hero] > *")].filter(
    (element) => !element.querySelector("[data-split]")
  );
  if (heroBits.length) {
    gsap.from(heroBits, {
      y: 16,
      opacity: 0,
      duration: 0.7,
      stagger: 0.07,
      ease: "power2.out",
      clearProps: "transform"
    });
  }

  const phone = document.querySelector("[data-phone]");
  if (phone) {
    gsap.from(phone, { y: 18, opacity: 0, duration: 0.9, ease: "power2.out", clearProps: "opacity" });
    gsap.to(phone, { y: -12, duration: 3.4, repeat: -1, yoyo: true, ease: "sine.inOut" });
  }

  document.querySelectorAll("[data-reveal]").forEach((element) => {
    gsap.from(element, {
      y: 22,
      opacity: 0,
      duration: 0.65,
      ease: "power2.out",
      scrollTrigger: { trigger: element, start: "top 90%" },
      clearProps: "transform"
    });
  });

  startSmooth();

  if (!bound) {
    bound = true;
    document.addEventListener("astro:before-swap", () => {
      stopSmooth();
      revertSplits();
      ScrollTrigger.getAll().forEach((trigger) => trigger.kill());
    });
  }
}
