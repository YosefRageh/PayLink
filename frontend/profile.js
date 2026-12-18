(() => {
  "use strict";

  const PROFILE_KEY = "paylinkLocalProfileV1";
  const $ = (selector) => document.querySelector(selector);

  let pendingPhoto = "";

  function loadProfile() {
    try {
      const saved = JSON.parse(localStorage.getItem(PROFILE_KEY) || "{}");
      return {
        name: typeof saved.name === "string" ? saved.name : "",
        photo: typeof saved.photo === "string" ? saved.photo : ""
      };
    } catch {
      return { name: "", photo: "" };
    }
  }

  function getInitial(name) {
    return (name.trim().charAt(0) || "P").toUpperCase();
  }

  function renderImage(container, photo, initial) {
    container.innerHTML = "";

    if (photo) {
      const img = document.createElement("img");
      img.src = photo;
      img.alt = "Profile photo";
      container.appendChild(img);
    } else {
      const span = document.createElement("span");
      span.textContent = initial;
      container.appendChild(span);
    }
  }

  function updateAvatar(profile) {
    const button = $("#profileButton");
    if (!button) return;

    const initial = getInitial(profile.name);

    renderImage(button, profile.photo, initial);

    button.setAttribute(
      "aria-label",
      profile.name ? `Open profile: ${profile.name}` : "Open profile"
    );

    button.title = profile.name || "Profile";
  }

  function renderPreview() {
    const name = $("#profileName").value.trim();
    const initial = getInitial(name || "PayLink");

    renderImage($("#profilePreview"), pendingPhoto, initial);
    $("#removeProfilePhoto").disabled = !pendingPhoto;
  }

  function openProfile() {
    const profile = loadProfile();

    $("#profileName").value = profile.name;
    $("#profilePhoto").value = "";
    pendingPhoto = profile.photo;

    renderPreview();
    $("#profileFeedback").textContent = "";
    $("#profileFeedback").className = "inline-feedback";

    $("#profileModal").classList.remove("hidden");
    $("#profileName").focus();
  }

  function closeProfile() {
    $("#profileModal").classList.add("hidden");
  }

  function processPhoto(file) {
    return new Promise((resolve, reject) => {
      if (!file) return reject(new Error("Choose a photo first."));

      const allowedTypes = ["image/jpeg", "image/png", "image/webp"];

      if (!allowedTypes.includes(file.type)) {
        return reject(new Error("Please choose a JPG, PNG or WebP image."));
      }

      if (file.size > 10 * 1024 * 1024) {
        return reject(new Error("Photo size must not exceed 10 MB."));
      }

      const objectUrl = URL.createObjectURL(file);
      const image = new Image();

      image.onload = () => {
        try {
          const maxSize = 512;
          const scale = Math.min(1, maxSize / Math.max(image.width, image.height));

          const canvas = document.createElement("canvas");
          canvas.width = Math.max(1, Math.round(image.width * scale));
          canvas.height = Math.max(1, Math.round(image.height * scale));

          const context = canvas.getContext("2d");
          context.drawImage(image, 0, 0, canvas.width, canvas.height);

          let result = canvas.toDataURL("image/jpeg", 0.82);

          if (result.length > 700000) {
            result = canvas.toDataURL("image/jpeg", 0.68);
          }

          URL.revokeObjectURL(objectUrl);
          resolve(result);
        } catch (error) {
          URL.revokeObjectURL(objectUrl);
          reject(new Error("Could not process this image."));
        }
      };

      image.onerror = () => {
        URL.revokeObjectURL(objectUrl);
        reject(new Error("The selected image could not be opened."));
      };

      image.src = objectUrl;
    });
  }

  async function handlePhotoChange(event) {
    const file = event.target.files[0];
    if (!file) return;

    try {
      pendingPhoto = await processPhoto(file);
      renderPreview();

      $("#profileFeedback").textContent = "Photo ready. Save your profile to keep it.";
      $("#profileFeedback").className = "inline-feedback success";
    } catch (error) {
      $("#profileFeedback").textContent = error.message;
      $("#profileFeedback").className = "inline-feedback error";
    }
  }

  function saveProfile() {
    const name = $("#profileName").value.trim();

    if (name.length > 50) {
      $("#profileFeedback").textContent = "Name must be 50 characters or fewer.";
      $("#profileFeedback").className = "inline-feedback error";
      return;
    }

    const profile = {
      name,
      photo: pendingPhoto
    };

    try {
      localStorage.setItem(PROFILE_KEY, JSON.stringify(profile));
      updateAvatar(profile);
      closeProfile();
    } catch {
      $("#profileFeedback").textContent =
        "Could not save the profile in this browser. Try a smaller image.";
      $("#profileFeedback").className = "inline-feedback error";
    }
  }

  function init() {
    updateAvatar(loadProfile());

    $("#profileButton").addEventListener("click", openProfile);
    $("#closeProfile").addEventListener("click", closeProfile);
    $("#cancelProfile").addEventListener("click", closeProfile);
    $("#saveProfile").addEventListener("click", saveProfile);

    $("#profilePhoto").addEventListener("change", handlePhotoChange);

    $("#profileName").addEventListener("input", renderPreview);

    $("#removeProfilePhoto").addEventListener("click", () => {
      pendingPhoto = "";
      $("#profilePhoto").value = "";
      renderPreview();

      $("#profileFeedback").textContent = "Photo removed. Save your profile to apply the change.";
      $("#profileFeedback").className = "inline-feedback";
    });

    $("#profileModal").addEventListener("click", (event) => {
      if (event.target.id === "profileModal") closeProfile();
    });

    document.addEventListener("keydown", (event) => {
      if (event.key === "Escape" && !$("#profileModal").classList.contains("hidden")) {
        closeProfile();
      }
    });
  }

  document.addEventListener("DOMContentLoaded", init);
})();